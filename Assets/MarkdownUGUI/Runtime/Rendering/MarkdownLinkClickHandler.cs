using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MarkdownUGUI.Rendering
{
    /// <summary>Resolves TMP link tags to MarkdownLinkTarget and forwards clicks to the render context.</summary>
    public sealed class MarkdownLinkClickHandler : MonoBehaviour, IPointerClickHandler
    {
        private TMP_Text _text;
        private Dictionary<string, MarkdownLinkTarget> _links;
        private MarkdownRenderContext _context;

        public void Configure(TMP_Text text, MarkdownRenderContext context, Dictionary<string, MarkdownLinkTarget> links)
        {
            _text = text;
            _context = context;
            _links = links;
        }

        public void Clear()
        {
            _text = null;
            _links = null;
            _context = null;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_text == null || _links == null || _links.Count == 0 || _context == null)
            {
                return;
            }
            if (_context.Theme != null && !_context.Theme.Inline.linksClickable)
            {
                return;
            }
            var linkIndex = TMP_TextUtilities.FindIntersectingLink(_text, eventData.position, eventData.pressEventCamera);
            if (linkIndex < 0)
            {
                return;
            }
            var linkInfo = _text.textInfo.linkInfo[linkIndex];
            var id = linkInfo.GetLinkID();
            if (_links.TryGetValue(id, out var target))
            {
                _context.HandleLink(target);
            }
        }
    }
}
