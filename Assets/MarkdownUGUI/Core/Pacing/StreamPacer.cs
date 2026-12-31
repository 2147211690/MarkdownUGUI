using System;
using System.Collections.Generic;
using System.Text;

namespace MarkdownUGUI.Core.Pacing
{
    /// <summary>Smoothes bursty network chunks into a steady reveal rate. Pure algorithm, no timers; caller passes time.</summary>
    public sealed class StreamPacer
    {
        private readonly StreamPacerOptions _options;
        private char[] _buffer = new char[256];
        private int _head;
        private int _tail;

        private readonly Queue<Arrival> _arrivals = new Queue<Arrival>();
        private readonly long[] _revealEnds;
        private readonly TimeSpan[] _revealTimes;
        private int _revealHead;
        private int _revealCount;
        private long _trimmedEnd;

        private long _arrived;
        private long _revealed;
        private double _carry;
        private double _rate;
        private TimeSpan? _lastPush;
        private TimeSpan? _lastTick;
        private bool _finished;
        private TimeSpan _finishTime;
        private double _drainRate;

        private struct Arrival
        {
            public long End;
            public TimeSpan Time;
        }

        public struct RevealBatch
        {
            public long End;
            public TimeSpan Time;
        }

        public StreamPacer(StreamPacerOptions options = null)
        {
            _options = options ?? StreamPacerOptions.Default;
            var history = Math.Max(1, _options.RevealHistory);
            _revealEnds = new long[history];
            _revealTimes = new TimeSpan[history];
        }

        public StreamPacerOptions Options => _options;

        public long Arrived => _arrived;
        public long Revealed => _revealed;
        public long Backlog => _arrived - _revealed;
        public bool IsFinished => _finished;
        public bool IsDrained => _finished && Backlog == 0;
        public double ArrivalRate => _rate;

        private int PendingLength => _tail - _head;

        public void Push(string text, TimeSpan now)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }
            Push(text.AsSpan(), now);
        }

        public void Push(ReadOnlySpan<char> text, TimeSpan now)
        {
            if (text.IsEmpty)
            {
                return;
            }
            if (_finished)
            {
                throw new InvalidOperationException("The stream has finished.");
            }
            if (_lastPush.HasValue && now > _lastPush.Value)
            {
                var instant = text.Length / Math.Max((now - _lastPush.Value).TotalSeconds, 0.001);
                _rate = _rate <= 0 ? instant : _rate * 0.8 + instant * 0.2;
            }
            _lastPush = now;
            if (Backlog == 0)
            {
                _lastTick = null;
            }
            AppendPending(text);
            _arrived += text.Length;
            _arrivals.Enqueue(new Arrival { End = _arrived, Time = now });
        }

        /// <summary>Finish the stream: remaining backlog is drained within MinDrain..MaxDrain.</summary>
        public void Finish(TimeSpan now)
        {
            if (_finished)
            {
                return;
            }
            _finished = true;
            _finishTime = now;
            var backlog = Backlog;
            if (backlog <= 0)
            {
                _drainRate = 0;
                return;
            }
            var minDrain = Math.Max(0.001, _options.MinDrain.TotalSeconds);
            var maxDrain = Math.Max(minDrain, _options.MaxDrain.TotalSeconds);
            var expected = _rate > 0 ? backlog / _rate : minDrain;
            var duration = Math.Max(minDrain, Math.Min(maxDrain, expected));
            _drainRate = backlog / duration;
        }

        /// <summary>Reveal all pending text immediately (used when the user jumps to the end).</summary>
        public string Flush(TimeSpan now)
        {
            if (PendingLength <= 0)
            {
                return string.Empty;
            }
            return Commit(PendingLength, now);
        }

        /// <summary>Return the text to display at this frame; may be empty.</summary>
        public string Tick(TimeSpan now)
        {
            var pending = PendingLength;
            if (pending <= 0)
            {
                _lastTick = now;
                return string.Empty;
            }

            var cut = 0;
            var forced = false;

            if (_finished)
            {
                if (now - _finishTime >= _options.MaxDrain)
                {
                    cut = pending;
                    forced = true;
                }
                else
                {
                    var elapsed = ElapsedSeconds(now);
                    var amount = _drainRate * elapsed + _carry;
                    cut = amount >= pending ? pending : (int)Math.Floor(amount);
                    _carry = amount - cut;
                }
            }
            else
            {
                if (pending >= _options.BypassThreshold)
                {
                    cut = pending;
                    forced = true;
                }
                else
                {
                    var elapsed = ElapsedSeconds(now);
                    var requiredRate = pending / _options.TargetLagSeconds;
                    var rate = Math.Max(_rate, requiredRate);
                    var amount = rate * elapsed + _carry;
                    cut = amount >= pending ? pending : (int)Math.Floor(amount);
                    _carry = amount - cut;

                    if (_options.SkipCompletedBlocks)
                    {
                        var blockEnd = FindCompletedBlockEnd(_buffer, _head, pending);
                        if (blockEnd > cut)
                        {
                            cut = blockEnd;
                        }
                    }

                    // Enforce MaxLag using the arrival queue.
                    var maxLag = _options.MaxLag;
                    long forcedEnd = 0;
                    while (_arrivals.Count > 0 && now - _arrivals.Peek().Time >= maxLag)
                    {
                        forcedEnd = _arrivals.Dequeue().End;
                    }
                    if (forcedEnd > 0)
                    {
                        var need = (int)Math.Min(pending, Math.Max(0, forcedEnd - _revealed));
                        if (need > cut)
                        {
                            cut = need;
                            forced = true;
                        }
                    }
                }
            }

            if (cut <= 0)
            {
                _lastTick = now;
                return string.Empty;
            }
            if (cut > pending)
            {
                cut = pending;
            }

            if (!forced)
            {
                cut = SnapToUnit(_buffer, _head, cut, pending, _options.Unit);
                if (cut <= 0)
                {
                    _lastTick = now;
                    return string.Empty;
                }
            }
            else
            {
                // Never split a surrogate pair even when forcing.
                if (cut < pending && cut > 0 && char.IsLowSurrogate(_buffer[_head + cut])
                    && char.IsHighSurrogate(_buffer[_head + cut - 1]))
                {
                    cut--;
                }
                if (cut <= 0)
                {
                    _lastTick = now;
                    return string.Empty;
                }
            }

            var result = Commit(cut, now);
            _lastTick = now;
            return result;
        }

        private double ElapsedSeconds(TimeSpan now)
        {
            if (!_lastTick.HasValue)
            {
                return 1.0 / 60.0;
            }
            var elapsed = (now - _lastTick.Value).TotalSeconds;
            if (elapsed < 0)
            {
                elapsed = 0;
            }
            return Math.Min(elapsed, 0.25);
        }

        private string Commit(int cut, TimeSpan now)
        {
            var result = new string(_buffer, _head, cut);
            _head += cut;
            _revealed += cut;
            _carry = 0;
            if (_head == _tail)
            {
                _head = 0;
                _tail = 0;
                if (_buffer.Length > 64 * 1024)
                {
                    _buffer = new char[4096];
                }
            }
            RecordReveal(cut, now);
            while (_arrivals.Count > 0 && _arrivals.Peek().End <= _revealed)
            {
                _arrivals.Dequeue();
            }
            return result;
        }

        private void AppendPending(ReadOnlySpan<char> text)
        {
            var pending = PendingLength;
            var needed = _tail + text.Length;
            if (needed > _buffer.Length)
            {
                if (_head > 0 && pending + text.Length <= _buffer.Length)
                {
                    Array.Copy(_buffer, _head, _buffer, 0, pending);
                    _head = 0;
                    _tail = pending;
                    needed = _tail + text.Length;
                }
                else
                {
                    var newSize = Math.Max(_buffer.Length * 2, pending + text.Length);
                    var next = new char[newSize];
                    Array.Copy(_buffer, _head, next, 0, pending);
                    _buffer = next;
                    _head = 0;
                    _tail = pending;
                    needed = _tail + text.Length;
                }
            }
            text.CopyTo(new Span<char>(_buffer, _tail, text.Length));
            _tail = needed;
        }

        private static int SnapToUnit(char[] buffer, int head, int cut, int pending, RevealUnit unit)
        {
            if (unit == RevealUnit.Character)
            {
                while (cut < pending && cut > 0 && char.IsLowSurrogate(buffer[head + cut])
                       && char.IsHighSurrogate(buffer[head + cut - 1]))
                {
                    cut--;
                }
                return cut;
            }

            var pos = cut;
            while (pos > 0 && pos < pending && !IsBoundary(buffer, head, pos, pending, unit))
            {
                pos--;
            }
            if (pos == 0)
            {
                // No boundary reached yet; wait for more text (unless the whole thing is short).
                return pending <= cut ? pending : 0;
            }
            return pos;
        }

        private static bool IsBoundary(char[] buffer, int head, int cut, int pending, RevealUnit unit)
        {
            if (cut <= 0 || cut >= pending)
            {
                return true;
            }
            var prev = buffer[head + cut - 1];
            var current = buffer[head + cut];
            if (unit == RevealUnit.Word)
            {
                if (char.IsWhiteSpace(prev) || char.IsWhiteSpace(current))
                {
                    return true;
                }
                if (IsCjk(prev) || IsCjk(current))
                {
                    return true;
                }
                if (char.IsPunctuation(prev))
                {
                    return true;
                }
                return false;
            }

            // Phrase: break after punctuation or newline (and include one trailing space).
            if (IsPhrasePunctuation(prev) || prev == '\n' || prev == '\r')
            {
                return true;
            }
            if (prev == ' ' && cut >= 2 && IsPhrasePunctuation(buffer[head + cut - 2]))
            {
                return true;
            }
            return false;
        }

        private static bool IsPhrasePunctuation(char c)
        {
            switch (c)
            {
                case ',':
                case '.':
                case ';':
                case ':':
                case '!':
                case '?':
                case '，':
                case '。':
                case '；':
                case '：':
                case '！':
                case '？':
                    return true;
                default:
                    return false;
            }
        }

        private static bool IsCjk(char c)
        {
            return (c >= 0x4E00 && c <= 0x9FFF) || (c >= 0x3400 && c <= 0x4DBF)
                || (c >= 0x3040 && c <= 0x30FF) || (c >= 0xAC00 && c <= 0xD7AF);
        }

        private static int FindCompletedBlockEnd(char[] buffer, int head, int pending)
        {
            // Last blank line ("\n\n", optionally "\r\n\r\n") in pending data.
            for (var i = pending - 1; i >= 1; i--)
            {
                if (buffer[head + i] != '\n')
                {
                    continue;
                }
                var prev = buffer[head + i - 1];
                if (prev == '\n')
                {
                    return i + 1;
                }
                if (prev == '\r' && i >= 2 && buffer[head + i - 2] == '\n')
                {
                    return i + 1;
                }
            }
            return 0;
        }

        private void RecordReveal(int count, TimeSpan now)
        {
            if (count <= 0)
            {
                return;
            }
            var capacity = _revealEnds.Length;
            if (_revealCount == capacity)
            {
                _trimmedEnd = _revealEnds[_revealHead];
                _revealHead = (_revealHead + 1) % capacity;
                _revealCount--;
            }
            var index = (_revealHead + _revealCount) % capacity;
            _revealEnds[index] = _revealed;
            _revealTimes[index] = now;
            _revealCount++;
        }

        /// <summary>
        /// Returns fading tail info for the last revealed characters: (count, oldestOpacity, newestOpacity).
        /// </summary>
        public (int Count, double OldestOpacity, double NewestOpacity) GetFadingTail(TimeSpan now, TimeSpan fadeDuration)
        {
            if (fadeDuration <= TimeSpan.Zero || _revealCount == 0)
            {
                return (0, 1, 1);
            }
            var capacity = _revealEnds.Length;
            var previousEnd = _trimmedEnd;
            long fadingFrom = -1;
            var oldest = TimeSpan.Zero;
            var newest = TimeSpan.Zero;
            for (var i = 0; i < _revealCount; i++)
            {
                var index = (_revealHead + i) % capacity;
                var end = _revealEnds[index];
                var time = _revealTimes[index];
                if (now - time < fadeDuration)
                {
                    if (fadingFrom < 0)
                    {
                        fadingFrom = previousEnd;
                        oldest = time;
                    }
                    newest = time;
                }
                previousEnd = end;
            }
            if (fadingFrom < 0)
            {
                return (0, 1, 1);
            }
            var durationMs = fadeDuration.TotalMilliseconds;
            var oldOpacity = Math.Max(0, Math.Min(1, (now - oldest).TotalMilliseconds / durationMs));
            var newOpacity = Math.Max(0, Math.Min(1, (now - newest).TotalMilliseconds / durationMs));
            var count = (int)Math.Max(0, _revealed - fadingFrom);
            return (count, oldOpacity, newOpacity);
        }

        public void CopyRevealBatches(List<RevealBatch> result)
        {
            if (result == null)
            {
                return;
            }
            result.Clear();
            var capacity = _revealEnds.Length;
            for (var i = 0; i < _revealCount; i++)
            {
                var index = (_revealHead + i) % capacity;
                result.Add(new RevealBatch { End = _revealEnds[index], Time = _revealTimes[index] });
            }
        }
    }
}
