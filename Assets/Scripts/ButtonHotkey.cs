using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Owner: Butian (keyboard twins)
// The keyboard twin of one uGUI Button: one of its keys clicks it while it is shown and interactable
// (and `when`, if set, holds). Added by KeyHotkeys.Bind; nothing needs it in a scene.
[DisallowMultipleComponent]
public class ButtonHotkey : MonoBehaviour
{
    public Key[] keys = new Key[0];
    public Func<bool> when;
    Button button;

    void Update()
    {
        if (DeveloperConsole.CapturesInput || DeveloperConsole.IsOpen) return;
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || keys == null) return;
        if (button == null) button = GetComponent<Button>();
        if (button == null || !button.IsActive() || !button.IsInteractable()) return;
        if (when != null && !when()) return;
        foreach (Key key in keys)
        {
            if (key == Key.None) continue;
            if (!keyboard[key].wasPressedThisFrame) continue;
            Sfx.Ui("ui_click");
            button.onClick.Invoke();
            return;
        }
    }
}
