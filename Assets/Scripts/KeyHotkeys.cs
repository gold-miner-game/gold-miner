using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Keyboard twins for the game's mouse buttons, so nothing needs a click: Esc to back out, Enter to
// confirm, E / letters / numbers for the rest (the key is shown on the button).
//   IMGUI (OnGUI buttons):   if (GUI.Button(r, "Sound [S]") || KeyHotkeys.Pressed(KeyCode.S)) ...
//   uGUI (Button components): KeyHotkeys.Bind(button, Key.Escape)
// Both stay quiet while the developer console has the keyboard.
public static class KeyHotkeys
{
    // Inside OnGUI: true on the key-down of any of these keys (the event is used, so one press is one action)
    public static bool Pressed(params KeyCode[] keys)
    {
        if (DeveloperConsole.CapturesInput) return false;
        Event e = Event.current;
        if (e == null || e.type != EventType.KeyDown || e.keyCode == KeyCode.None) return false;
        foreach (KeyCode k in keys)
            if (e.keyCode == k) { e.Use(); return true; }
        return false;
    }

    // A uGUI Button that also clicks on these keys while it is shown and interactable.
    // `when` (optional) adds a condition, e.g. no other card open on top of it
    public static ButtonHotkey Bind(Button button, Func<bool> when, params Key[] keys)
    {
        if (button == null) return null;
        ButtonHotkey hotkey = button.GetComponent<ButtonHotkey>();
        if (hotkey == null) hotkey = button.gameObject.AddComponent<ButtonHotkey>();
        hotkey.keys = keys;
        hotkey.when = when;
        return hotkey;
    }

    public static ButtonHotkey Bind(Button button, params Key[] keys) => Bind(button, null, keys);

    // 1..9 as top-row digit keys (index 0 -> Digit1); Key.None past 9
    public static Key Digit(int index) => index >= 0 && index < 9 ? Key.Digit1 + index : Key.None;
    public static Key Numpad(int index) => index >= 0 && index < 9 ? Key.Numpad1 + index : Key.None;
}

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
