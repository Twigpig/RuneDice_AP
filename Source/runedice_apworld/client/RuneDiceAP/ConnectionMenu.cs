using System;
using UnityEngine;

namespace RuneDiceAP
{
    /// <summary>
    /// IMGUI connection menu shared by the MelonLoader and BepInEx variants.
    /// Uses raw Event.current keyboard events instead of GUI.TextField, because
    /// GUIStateObjects.GetStateObject is stripped from the IL2CPP build.
    /// </summary>
    public sealed class ConnectionMenu
    {
        private const float MenuWidth = 640f;
        private const float MenuHeight = 380f;

        private bool _guiStyleConfigured;

        public bool IsOpen { get; private set; }
        public bool NativeMode { get; set; }
        public int FocusedField { get; set; } = -1;
        public string Host { get; set; } = "";
        public string Port { get; set; } = "";
        public string Slot { get; set; } = "";
        public string Password { get; set; } = "";
        public string Message { get; set; } = "";
        public string SaveLocation { get; set; } = "UserData/MelonPreferences.cfg";

        public Func<string> Status { get; set; } = () => "";
        public Func<(string Host, string Port, string Slot, string Password)> LoadDraft { get; set; } =
            () => ("", "", "", "");
        public Action<string, int, string, string>? Connect { get; set; }
        public Action? Disconnect { get; set; }
        public Action<string, int, string, string>? Save { get; set; }
        public Action<string>? Log { get; set; }

        public void Toggle()
        {
            IsOpen = !IsOpen;
            if (IsOpen)
            {
                (string host, string port, string slot, string password) = LoadDraft();
                Host = host;
                Port = port;
                Slot = slot;
                Password = password;
                Message = "";
                FocusedField = 0;
                Log?.Invoke("Connection menu opened.");
            }
            else
            {
                Log?.Invoke("Connection menu closed.");
            }
        }

        public void Close()
        {
            if (IsOpen)
            {
                IsOpen = false;
                Log?.Invoke("Connection menu closed.");
            }
        }

        public void HandleHotkey()
        {
            try
            {
                Event? evt = Event.current;
                if (evt == null || evt.type != EventType.KeyDown)
                {
                    return;
                }

                if (evt.keyCode == KeyCode.F8)
                {
                    evt.Use();
                    Toggle();
                }
                else if (IsOpen && evt.keyCode == KeyCode.Escape)
                {
                    evt.Use();
                    Close();
                }
            }
            catch
            {
                // The hotkey must never break the game's GUI loop.
            }
        }

        private bool Validate(out string host, out int port, out string slot, out string error)
        {
            host = (Host ?? "").Trim();
            slot = (Slot ?? "").Trim();
            port = 0;
            error = "";
            if (host.Length == 0)
            {
                error = "Server address cannot be empty.";
                return false;
            }

            if (host.Contains(" "))
            {
                error = "Server address cannot contain spaces.";
                return false;
            }

            if (!int.TryParse((Port ?? "").Trim(), out port) || port < 1 || port > 65535)
            {
                error = "Port must be a number between 1 and 65535.";
                return false;
            }

            if (slot.Length == 0)
            {
                error = "Slot name cannot be empty.";
                return false;
            }

            return true;
        }

        private string GetFieldValue(int fieldId)
        {
            return fieldId switch
            {
                0 => Host ?? "",
                1 => Port ?? "",
                2 => Slot ?? "",
                3 => Password ?? "",
                _ => "",
            };
        }

        private void SetFieldValue(int fieldId, string value)
        {
            switch (fieldId)
            {
                case 0: Host = value; break;
                case 1: Port = value; break;
                case 2: Slot = value; break;
                case 3: Password = value; break;
            }
        }

        private int MaxLengthFor(int fieldId)
        {
            return fieldId switch
            {
                1 => 5,
                0 => 200,
                _ => 100,
            };
        }

        private bool ProcessKey(Event evt, int fieldId, ref string value)
        {
            if (evt.keyCode == KeyCode.Backspace)
            {
                if (value.Length > 0)
                {
                    value = value[..^1];
                }

                return true;
            }

            if (evt.keyCode == KeyCode.Delete)
            {
                value = "";
                return true;
            }

            if (evt.keyCode == KeyCode.Tab)
            {
                FocusedField = (fieldId + 1) % 4;
                return true;
            }

            if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
            {
                TryConnect();
                return true;
            }

            if (evt.character >= ' ' && evt.character != '\u007f' && value.Length < MaxLengthFor(fieldId))
            {
                value += evt.character;
                return true;
            }

            return false;
        }

        /// <summary>Called every IMGUI pass while the native panel is shown.</summary>
        public void HandleKeyboardInput()
        {
            if (!IsOpen || FocusedField < 0)
            {
                return;
            }

            Event? evt = Event.current;
            if (evt == null || evt.type != EventType.KeyDown)
            {
                return;
            }

            string value = GetFieldValue(FocusedField);
            if (ProcessKey(evt, FocusedField, ref value))
            {
                SetFieldValue(FocusedField, value);
                evt.Use();
            }
        }

        private string DrawField(Rect rect, string value, int fieldId, int maxLength, bool masked)
        {
            value ??= "";
            Event? evt = Event.current;
            if (evt != null && evt.type == EventType.MouseDown && rect.Contains(evt.mousePosition))
            {
                FocusedField = fieldId;
                evt.Use();
            }

            if (evt != null && evt.type == EventType.KeyDown && FocusedField == fieldId)
            {
                if (ProcessKey(evt, fieldId, ref value))
                {
                    evt.Use();
                }
            }

            string display = masked ? new string('*', value.Length) : value;
            if (FocusedField == fieldId)
            {
                display += "|";
            }

            GUI.Box(rect, display);
            return value;
        }

        private bool DrawButton(Rect rect, string text)
        {
            Event? evt = Event.current;
            bool clicked = evt != null && evt.type == EventType.MouseUp && rect.Contains(evt.mousePosition);
            GUI.Box(rect, text);
            if (clicked)
            {
                evt!.Use();
            }

            return clicked;
        }

        public void TryConnect()
        {
            if (!Validate(out string host, out int port, out string slot, out string error))
            {
                Message = error;
                return;
            }

            Message = "";
            Connect?.Invoke(host, port, slot, Password ?? "");
        }

        public void TrySave()
        {
            if (!Validate(out string host, out int port, out string slot, out string error))
            {
                Message = error;
                return;
            }

            Save?.Invoke(host, port, slot, Password ?? "");
        }

        public void RequestDisconnect()
        {
            Message = "";
            Disconnect?.Invoke();
        }

        public void Draw()
        {
            if (!IsOpen || NativeMode)
            {
                return;
            }

            try
            {
                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;
            }
            catch
            {
                // Cursor access can fail before the first scene is ready.
            }

            try
            {
                if (!_guiStyleConfigured && GUI.skin != null)
                {
                    GUI.skin.label.fontSize = 16;
                    GUI.skin.button.fontSize = 16;
                    GUI.skin.box.fontSize = 16;
                    _guiStyleConfigured = true;
                }

                float x = Math.Max(20f, (Screen.width - MenuWidth) / 2f);
                float y = Math.Max(20f, (Screen.height - MenuHeight) / 2f);
                Rect panel = new Rect(x, y, MenuWidth, MenuHeight);
                GUI.Box(panel, "Rune Dice Archipelago - Connection Menu (F8 to close)");

                float left = panel.x + 16f;
                float top = panel.y + 36f;
                float labelWidth = 150f;
                float fieldX = left + labelWidth;
                float fieldWidth = panel.width - labelWidth - 32f;
                float row = 34f;

                GUI.Label(new Rect(left, top, labelWidth, 24f), "Server");
                Host = DrawField(new Rect(fieldX, top, fieldWidth, 24f), Host, 0, 200, false);
                top += row;

                GUI.Label(new Rect(left, top, labelWidth, 24f), "Port");
                Port = DrawField(new Rect(fieldX, top, 120f, 24f), Port, 1, 5, false);
                top += row;

                GUI.Label(new Rect(left, top, labelWidth, 24f), "Slot Name");
                Slot = DrawField(new Rect(fieldX, top, fieldWidth, 24f), Slot, 2, 100, false);
                top += row;

                GUI.Label(new Rect(left, top, labelWidth, 24f), "Password");
                Password = DrawField(new Rect(fieldX, top, fieldWidth, 24f), Password, 3, 100, true);
                top += row + 4f;

                GUI.Label(new Rect(left, top, panel.width - 32f, 24f), "Status: " + (Status?.Invoke() ?? ""));
                top += 28f;

                if (!string.IsNullOrEmpty(Message))
                {
                    GUI.Label(new Rect(left, top, panel.width - 32f, 24f), Message);
                }

                float buttonWidth = 130f;
                float buttonGap = 10f;
                float buttonY = panel.y + panel.height - 104f;
                if (DrawButton(new Rect(left, buttonY, buttonWidth, 30f), "Connect"))
                {
                    FocusedField = -1;
                    TryConnect();
                }

                if (DrawButton(new Rect(left + buttonWidth + buttonGap, buttonY, buttonWidth, 30f), "Disconnect"))
                {
                    FocusedField = -1;
                    RequestDisconnect();
                }

                if (DrawButton(new Rect(left + 2f * (buttonWidth + buttonGap), buttonY, buttonWidth, 30f), "Save"))
                {
                    FocusedField = -1;
                    TrySave();
                }

                if (DrawButton(new Rect(left + 3f * (buttonWidth + buttonGap), buttonY, buttonWidth, 30f), "Close"))
                {
                    FocusedField = -1;
                    Close();
                }

                GUI.Label(new Rect(left, panel.y + panel.height - 66f, panel.width - 32f, 22f),
                    "Click a field to edit (Tab: next, Enter: connect).");
                GUI.Label(new Rect(left, panel.y + panel.height - 44f, panel.width - 32f, 22f),
                    $"F8 toggles this menu. Settings saved to {SaveLocation}.");
            }
            catch (Exception e)
            {
                Log?.Invoke($"Could not draw connection menu: {e}");
                IsOpen = false;
            }
        }

        public void SetSavedMessage(string host, int port, string slot)
        {
            Message = $"Saved {host}:{port} as {slot}. Click Connect to apply.";
        }
    }
}
