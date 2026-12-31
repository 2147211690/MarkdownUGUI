# Third-party notices

## Markdig 0.41.3

`Markdig.dll` (netstandard2.1) is redistributed unmodified from the Markdig NuGet package 0.41.3.

- Project: https://github.com/xoofx/markdig
- License: BSD-2-Clause

```
Copyright (c) 2016-2025, Alexandre Mutel
All rights reserved.

Redistribution and use in source and binary forms, with or without modification,
are permitted provided that the following conditions are met:

1. Redistributions of source code must retain the above copyright notice, this
   list of conditions and the following disclaimer.
2. Redistributions in binary form must reproduce the above copyright notice,
   this list of conditions and the following disclaimer in the documentation
   and/or other materials provided with the distribution.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS" AND
ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE IMPLIED
WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE DISCLAIMED.
IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE LIABLE FOR ANY DIRECT,
INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING,
BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE, DATA,
OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY,
WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE)
ARISING IN ANY WAY OUT OF THE USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE
POSSIBILITY OF SUCH DAMAGE.
```

## Streaming design inspiration

- TKCode.Arc / TKCode.Arc.StreamMark (https://github.com/AIDotNet/TKCode.Arc), MIT License.
  The streaming architecture (background coalescing parser worker, immutable snapshots, block-level diff,
  frame-driven pacer and reveal state) is inspired by StreamMark.
- vercel/streamdown `remend` (https://github.com/vercel/streamdown), Apache-2.0.
  The incomplete-markdown tail healing behavior is inspired by remend. This project contains its own
  C# 9 compatible implementation rather than copied source.


## libwebp native binaries

`Plugins/x86_64/libwebp.dll` and `Plugins/x86_64/libsharpyuv.dll` are redistributed from the
`Imazen.WebP.NativeRuntime.win-x64` 1.6.1 NuGet package (https://github.com/imazen/libwebp-net) and contain
Google's libwebp library (https://chromium.googlesource.com/webm/libwebp).

- libwebp: BSD-3-Clause, Copyright (c) 2010, Google Inc. All rights reserved.
- Redistribution and use in source and binary forms, with or without modification, are permitted provided that
  the following conditions are met: (1) redistributions of source code must retain the above copyright notice,
  this list of conditions and the following disclaimer; (2) redistributions in binary form must reproduce the
  above copyright notice, this list of conditions and the following disclaimer in the documentation and/or other
  materials provided with the distribution; (3) neither the name of Google Inc. nor the names of its contributors
  may be used to endorse or promote products derived from this software without specific prior written permission.
  THIS SOFTWARE IS PROVIDED "AS IS" WITHOUT WARRANTY OF ANY KIND.

## Twemoji emoji graphics

`Resources/MarkdownSprites/Twemoji_*.png` and `Resources/MarkdownSprites/Twemoji_*.asset` contain emoji
graphics derived from Twemoji (https://github.com/jdecked/twemoji), Copyright (c) Twitter, Inc. and other
contributors. The graphics are licensed under Creative Commons Attribution 4.0 International (CC-BY 4.0):
https://creativecommons.org/licenses/by/4.0/. The emoji PNGs were packed into 72 px TMP sprite atlases and
TMP_SpriteAsset metadata was generated for MarkdownUGUI. Full license text is included in
`Resources/MarkdownSprites/TWEMOJI-LICENSE.txt`.
