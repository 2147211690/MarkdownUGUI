using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MarkdownUGUI.Rendering
{
    /// <summary>Forwards scroll wheel events to another ScrollRect (for example from a sticky table header to the body).</summary>
    public sealed class MarkdownScrollWheelForwarder : MonoBehaviour, IScrollHandler
    {
        public ScrollRect target;
        /// <summary>Used when <see cref="target"/> cannot scroll vertically (e.g. a horizontally-wide table window).</summary>
        public ScrollRect fallback;

        public void OnScroll(PointerEventData eventData)
        {
            if (eventData == null)
            {
                return;
            }
            if (target != null && target.vertical && target.content != null && target.viewport != null
                && target.content.rect.height > target.viewport.rect.height + 0.5f)
            {
                target.OnScroll(eventData);
                return;
            }
            if (fallback != null)
            {
                fallback.OnScroll(eventData);
            }
        }
    }
}
