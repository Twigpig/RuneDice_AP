using System;
using System.Collections.Generic;
using Il2CppRogue2048;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace RuneDiceAP
{
    /// <summary>
    /// Native-styled Archipelago connection window built from the game's own UI templates:
    /// the Settings window background/title and the main-menu button sprite/font.
    /// </summary>
    internal sealed class NativeConnectionPanel
    {
        private const float PanelWidth = 800f;
        private const float PanelHeight = 750f;

        private readonly ConnectionMenu _menu;
        private readonly MainMenuUI _mainMenu;
        private readonly MenuButton _buttonTemplate;

        private GameObject? _root;
        private GameObject? _panel;
        private TMP_Text? _statusText;
        private TMP_Text? _messageText;
        private readonly TMP_Text?[] _fieldTexts = new TMP_Text?[4];
        private readonly string[] _lastFieldValues = { null!, null!, null!, null! };
        private string _lastStatus = null!;
        private string _lastMessage = null!;
        private bool _failed;
        private readonly List<UnityAction> _callbacks = new();

        public NativeConnectionPanel(ConnectionMenu menu, MainMenuUI mainMenu, MenuButton buttonTemplate)
        {
            _menu = menu;
            _mainMenu = mainMenu;
            _buttonTemplate = buttonTemplate;
        }

        public bool IsBuilt => _panel != null;

        public bool TryBuild()
        {
            if (_panel != null)
            {
                return true;
            }

            if (_failed)
            {
                return false;
            }

            try
            {
                SettingsUI[] settingsList = Resources.FindObjectsOfTypeAll<SettingsUI>();
                SettingsUI? settings = null;
                foreach (SettingsUI candidate in settingsList)
                {
                    if (candidate != null)
                    {
                        settings = candidate;
                        break;
                    }
                }

                if (settings == null)
                {
                    return false;
                }

                Transform settingsRoot = settings.transform;
                Transform? windowTemplate = settingsRoot.Find("Window");
                Transform? titleTemplate = settingsRoot.Find("Title");
                Transform? dimTemplate = settingsRoot.Find("Background");
                Transform? textTemplate = _buttonTemplate.transform.Find("Text");
                Transform? backgroundTemplate = _buttonTemplate.transform.Find("Background");
                if (windowTemplate == null || titleTemplate == null || dimTemplate == null ||
                    textTemplate == null || backgroundTemplate == null)
                {
                    MelonLogger.Error("[RuneDiceAP] Native menu templates were not found.");
                    _failed = true;
                    return false;
                }

                Transform canvas = _mainMenu.transform.parent;
                _root = UnityEngine.Object.Instantiate<GameObject>(dimTemplate.gameObject, canvas);
                _root.name = "ArchipelagoUI";
                _root.SetActive(true);
                _root.transform.SetAsLastSibling();

                _panel = UnityEngine.Object.Instantiate<GameObject>(windowTemplate.gameObject, _root.transform);
                _panel.name = "ArchipelagoWindow";
                _panel.SetActive(false);
                for (int i = _panel.transform.childCount - 1; i >= 0; i--)
                {
                    GameObject child = _panel.transform.GetChild(i).gameObject;
                    child.SetActive(false);
                    UnityEngine.Object.Destroy(child);
                }

                RectTransform panelRect = _panel.GetComponent<RectTransform>();
                panelRect.anchorMin = new Vector2(0.5f, 0.5f);
                panelRect.anchorMax = new Vector2(0.5f, 0.5f);
                panelRect.pivot = new Vector2(0.5f, 0.5f);
                panelRect.anchoredPosition = new Vector2(0f, 0f);
                panelRect.sizeDelta = new Vector2(PanelWidth, PanelHeight);
                _panel.SetActive(true);
                _panel.transform.SetAsLastSibling();

                GameObject title = UnityEngine.Object.Instantiate<GameObject>(titleTemplate.gameObject, _panel.transform);
                title.name = "ArchipelagoTitle";
                title.SetActive(true);
                RectTransform titleRect = title.GetComponent<RectTransform>();
                titleRect.anchorMin = new Vector2(0.5f, 1f);
                titleRect.anchorMax = new Vector2(0.5f, 1f);
                titleRect.pivot = new Vector2(0.5f, 0.5f);
                titleRect.anchoredPosition = new Vector2(0f, -35f);
                TMP_Text titleText = title.GetComponentInChildren<TMP_Text>(true);
                if (titleText != null)
                {
                    StripLocalizator(titleText.gameObject);
                    titleText.text = "Archipelago";
                }

                GameObject textTemplateObject = textTemplate.gameObject;
                GameObject backgroundTemplateObject = backgroundTemplate.gameObject;

                AddField(0, "Server", 180f, 90f, 520f, textTemplateObject, backgroundTemplateObject);
                AddField(1, "Port", 115f, -75f, 180f, textTemplateObject, backgroundTemplateObject);
                AddField(2, "Slot Name", 50f, 90f, 520f, textTemplateObject, backgroundTemplateObject);
                AddField(3, "Password", -15f, 90f, 520f, textTemplateObject, backgroundTemplateObject);

                _statusText = AddText(textTemplateObject, -360f, -80f, 720f, 40f, 26f, TextAlignmentOptions.MidlineLeft);
                _messageText = AddText(textTemplateObject, -360f, -118f, 720f, 36f, 22f, TextAlignmentOptions.MidlineLeft);

                float buttonY = -195f;
                float buttonWidth = 170f;
                float buttonHeight = 56f;
                AddButton(textTemplateObject, backgroundTemplateObject, "Connect", -277.5f, buttonY, buttonWidth, buttonHeight,
                    () => { _menu.FocusedField = -1; _menu.TryConnect(); });
                AddButton(textTemplateObject, backgroundTemplateObject, "Disconnect", -92.5f, buttonY, buttonWidth, buttonHeight,
                    () => { _menu.FocusedField = -1; _menu.RequestDisconnect(); });
                AddButton(textTemplateObject, backgroundTemplateObject, "Save", 92.5f, buttonY, buttonWidth, buttonHeight,
                    () => { _menu.FocusedField = -1; _menu.TrySave(); });
                AddButton(textTemplateObject, backgroundTemplateObject, "Close", 277.5f, buttonY, buttonWidth, buttonHeight,
                    () => { _menu.FocusedField = -1; _menu.Close(); });

                AddText(textTemplateObject, -360f, -265f, 720f, 30f, 19f, TextAlignmentOptions.MidlineLeft)
                    .text = "Click a field to edit (Tab: next, Enter: connect).";
                AddText(textTemplateObject, -360f, -295f, 720f, 30f, 19f, TextAlignmentOptions.MidlineLeft)
                    .text = $"F8 toggles this menu. Settings saved to {_menu.SaveLocation}.";

                _menu.NativeMode = true;
                _root.SetActive(false);
                return true;
            }
            catch (Exception e)
            {
                MelonLogger.Error($"[RuneDiceAP] Failed to build the native connection window: {e}");
                _failed = true;
                _menu.NativeMode = false;
                if (_root != null)
                {
                    try
                    {
                        UnityEngine.Object.Destroy(_root);
                    }
                    catch
                    {
                        // Ignore cleanup failure.
                    }
                }

                _root = null;
                _panel = null;
                return false;
            }
        }

        private static void StripLocalizator(GameObject go)
        {
            try
            {
                TMP_TextLocalizator? localizator = go.GetComponent<TMP_TextLocalizator>();
                if (localizator != null)
                {
                    localizator.enabled = false;
                    UnityEngine.Object.Destroy(localizator);
                }
            }
            catch
            {
                // Localization component is optional.
            }
        }

        private TMP_Text AddText(GameObject textTemplate, float x, float y, float width, float height,
            float fontSize, TextAlignmentOptions alignment)
        {
            GameObject go = UnityEngine.Object.Instantiate<GameObject>(textTemplate, _panel!.transform);
            go.name = "ArchipelagoText";
            go.SetActive(true);
            StripLocalizator(go);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x + width / 2f, y);
            rect.sizeDelta = new Vector2(width, height);
            TMP_Text text = go.GetComponent<TMP_Text>();
            text.text = "";
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.enableWordWrapping = false;
            text.raycastTarget = false;
            return text;
        }

        private void AddField(int fieldId, string label, float y, float fieldX, float fieldWidth,
            GameObject textTemplate, GameObject backgroundTemplate)
        {
            AddText(textTemplate, -360f, y, 175f, 44f, 30f, TextAlignmentOptions.MidlineLeft).text = label;
            GameObject fieldObject = UnityEngine.Object.Instantiate<GameObject>(backgroundTemplate, _panel!.transform);
            fieldObject.name = $"ArchipelagoField{fieldId}";
            fieldObject.SetActive(true);
            RectTransform rect = fieldObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(fieldX, y);
            rect.sizeDelta = new Vector2(fieldWidth, 52f);

            Image image = fieldObject.GetComponent<Image>();
            if (image != null)
            {
                image.raycastTarget = true;
            }

            Button button = fieldObject.AddComponent<Button>();
            if (image != null)
            {
                button.targetGraphic = image;
            }

            button.transition = Selectable.Transition.None;
            int capturedField = fieldId;
            System.Action onClick = () => { _menu.FocusedField = capturedField; };
            UnityAction unityAction = onClick;
            button.onClick.AddListener(unityAction);
            _callbacks.Add(unityAction);

            float textWidth = fieldWidth - 32f;
            _fieldTexts[fieldId] = AddText(textTemplate, -textWidth / 2f, 0f, textWidth, 44f, 30f,
                TextAlignmentOptions.MidlineLeft);
            _fieldTexts[fieldId]!.transform.SetParent(fieldObject.transform, false);
        }

        private void AddButton(GameObject textTemplate, GameObject backgroundTemplate, string label,
            float x, float y, float width, float height, System.Action onClick)
        {
            GameObject buttonObject = UnityEngine.Object.Instantiate<GameObject>(backgroundTemplate, _panel!.transform);
            buttonObject.name = "ArchipelagoButton" + label;
            buttonObject.SetActive(true);
            RectTransform rect = buttonObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);

            Image image = buttonObject.GetComponent<Image>();
            if (image != null)
            {
                image.raycastTarget = true;
            }

            Button button = buttonObject.AddComponent<Button>();
            if (image != null)
            {
                button.targetGraphic = image;
            }

            button.transition = Selectable.Transition.None;
            UnityAction unityAction = onClick;
            button.onClick.AddListener(unityAction);
            _callbacks.Add(unityAction);

            float textWidth = width - 16f;
            TMP_Text text = AddText(textTemplate, -textWidth / 2f, 0f, textWidth, height - 8f, 27f,
                TextAlignmentOptions.Center);
            text.text = label;
            text.transform.SetParent(buttonObject.transform, false);
        }

        private void SetFieldText(int index, string value)
        {
            TMP_Text? text = _fieldTexts[index];
            if (text == null)
            {
                return;
            }

            string display = index == 3 ? new string('*', value.Length) : value;
            if (_menu.FocusedField == index)
            {
                display += "|";
            }

            if (!string.Equals(_lastFieldValues[index], display, StringComparison.Ordinal))
            {
                _lastFieldValues[index] = display;
                text.text = display;
            }
        }

        public void Pump()
        {
            if (!TryBuild())
            {
                return;
            }

            bool show = _menu.IsOpen && _mainMenu != null && _mainMenu.gameObject.activeInHierarchy;
            if (_root != null && _root.activeSelf != show)
            {
                _root.SetActive(show);
            }

            if (!show)
            {
                return;
            }

            SetFieldText(0, _menu.Host ?? "");
            SetFieldText(1, _menu.Port ?? "");
            SetFieldText(2, _menu.Slot ?? "");
            SetFieldText(3, _menu.Password ?? "");

            string status = "Status: " + (_menu.Status?.Invoke() ?? "");
            if (!string.Equals(status, _lastStatus, StringComparison.Ordinal))
            {
                _lastStatus = status;
                if (_statusText != null)
                {
                    _statusText.text = status;
                }
            }

            string message = _menu.Message ?? "";
            if (!string.Equals(message, _lastMessage, StringComparison.Ordinal))
            {
                _lastMessage = message;
                if (_messageText != null)
                {
                    _messageText.text = message;
                }
            }
        }
    }
}
