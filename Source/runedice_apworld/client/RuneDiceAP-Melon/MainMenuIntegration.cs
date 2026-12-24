using System;
using Il2CppRogue2048;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;

namespace RuneDiceAP
{
    /// <summary>
    /// Adds an "Archipelago" entry to the game's own main menu by cloning an existing
    /// MenuButton (same sprite, font, hover animation and navigation).
    /// </summary>
    internal sealed class MainMenuIntegration
    {
        private const string ButtonName = "Archipelago";

        private readonly Action _onOpen;
        private readonly ConnectionMenu _menu;
        private MenuButton? _button;
        private NativeConnectionPanel? _nativePanel;
        private bool _injected;
        private bool _failed;

        public MainMenuIntegration(Action onOpen, ConnectionMenu menu)
        {
            _onOpen = onOpen;
            _menu = menu;
        }

        public MenuButton? Button => _button;

        public void Pump()
        {
            if (_injected)
            {
                _nativePanel?.Pump();
                return;
            }

            if (_failed)
            {
                return;
            }

            try
            {
                MainMenuUI[] menus = Resources.FindObjectsOfTypeAll<MainMenuUI>();
                foreach (MainMenuUI menu in menus)
                {
                    if (menu == null || !menu.gameObject.activeInHierarchy)
                    {
                        continue;
                    }

                    Inject(menu);
                    if (_injected)
                    {
                        return;
                    }
                }
            }
            catch (Exception e)
            {
                _failed = true;
                MelonLogger.Error($"[RuneDiceAP] Could not add the main menu button: {e}");
            }
        }

        private void Inject(MainMenuUI menu)
        {
            MenuButton? template = menu._almanacButton ?? menu._settingsButton;
            if (template == null)
            {
                return;
            }

            Transform parent = template.transform.parent;
            GameObject clone = UnityEngine.Object.Instantiate<GameObject>(template.gameObject, parent);
            if (clone == null)
            {
                MelonLogger.Error("[RuneDiceAP] Instantiating the main menu button returned null.");
                _failed = true;
                return;
            }

            clone.name = ButtonName;
            clone.SetActive(true);

            TMP_Text? label = clone.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                label.text = ButtonName;
            }

            MenuButton? button = clone.GetComponent<MenuButton>();
            if (button != null)
            {
                System.Action open = () =>
                {
                    MelonLogger.Msg("[RuneDiceAP] Main menu Archipelago button clicked.");
                    _onOpen();
                };
                System.Action pre = () => { };
                Il2CppSystem.Action il2Open = open;
                Il2CppSystem.Action il2Pre = pre;
                try
                {
                    IControllButton? controllButton = button.TryCast<IControllButton>();
                    if (menu._buttonsController != null && controllButton != null)
                    {
                        menu._buttonsController.RegisterButton(controllButton, il2Open, il2Pre);
                    }
                    else
                    {
                        button.SetCallbacks(il2Open, il2Pre);
                    }
                }
                catch (Exception e)
                {
                    MelonLogger.Warning($"[RuneDiceAP] RegisterButton failed, using SetCallbacks: {e.Message}");
                    button.SetCallbacks(il2Open, il2Pre);
                }

                _button = button;
            }

            try
            {
                _nativePanel = new NativeConnectionPanel(_menu, menu, template);
                if (!_nativePanel.TryBuild())
                {
                    MelonLogger.Warning("[RuneDiceAP] Native connection window unavailable; keeping the F8 overlay.");
                }
            }
            catch (Exception e)
            {
                MelonLogger.Warning($"[RuneDiceAP] Native connection window failed to build: {e}");
            }

            if (menu._quitButton != null && button != null)
            {
                clone.transform.SetSiblingIndex(menu._quitButton.transform.GetSiblingIndex());
            }

            try
            {
                RectTransform? rect = parent.TryCast<RectTransform>();
                if (rect != null)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
                }
            }
            catch (Exception e)
            {
                MelonLogger.Warning($"[RuneDiceAP] Layout rebuild failed: {e.Message}");
            }

            _injected = true;
            MelonLogger.Msg("[RuneDiceAP] Added the Archipelago button to the main menu.");
        }
    }
}
