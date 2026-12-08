using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace KeeperOfMemories.Audio
{
    /// <summary>Sonido al pasar por encima / seleccionar y al pulsar un botón de la UI.</summary>
    [RequireComponent(typeof(Selectable))]
    public class UIButtonSounds : MonoBehaviour, IPointerEnterHandler, ISelectHandler
    {
        private Button _button;

        private void Awake()
        {
            _button = GetComponent<Button>();
            if (_button != null) _button.onClick.AddListener(() => AudioManager.PlaySfx(Sfx.UiClick));
        }

        public void OnPointerEnter(PointerEventData eventData) => Hover();
        public void OnSelect(BaseEventData eventData) => Hover();

        private void Hover()
        {
            if (_button == null || _button.interactable) AudioManager.PlaySfx(Sfx.UiHover, 0.7f);
        }
    }
}
