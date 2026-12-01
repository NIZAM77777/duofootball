using System.Collections.Generic;
using MFR.Core;
using MFR.Core.Progress;
using UnityEngine;
using UnityEngine.UI;

namespace MFR.Game
{
    /// <summary>
    /// Locker room: change your name and your footballer's look. Items unlock as you level up, or earlier with coins
    /// earned in matches. No real-money purchases.
    /// </summary>
    public sealed class LockerRoom : MonoBehaviour
    {
        public const int PreviewLayer = 31;
        private static readonly (CosmeticSlot slot, string label)[] Tabs =
        {
            (CosmeticSlot.HairStyle, "HAIR"), (CosmeticSlot.HairColor, "COLOUR"), (CosmeticSlot.Skin, "SKIN"),
            (CosmeticSlot.KitPattern, "KIT"), (CosmeticSlot.Boots, "BOOTS"), (CosmeticSlot.Accessory, "EXTRAS"),
        };

        private CosmeticSlot _slot = CosmeticSlot.HairStyle;
        private Transform _grid;
        private Text _wallet;
        private InputField _name;
        private readonly List<Button> _tabButtons = new List<Button>();
        private Transform _rig;
        private Camera _cam;
        private RenderTexture _rt;
        private FootballerView _preview;

        public static LockerRoom Create(Transform parent, System.Action onBack)
        {
            var panel = Ui.Panel("LockerRoom", parent, Palette.Panel);
            Ui.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -30), new Vector2(1600, 880));
            var lr = panel.gameObject.AddComponent<LockerRoom>();
            var t = panel.transform;
            Ui.Place(Ui.Text("Title", t, "LOCKER ROOM", 64, Color.white).rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -55), new Vector2(1000, 80));

            // Preview.
            lr._rt = new RenderTexture(512, 768, 16) { name = "LockerPreview" };
            var raw = Ui.Rect("Preview", t).gameObject.AddComponent<RawImage>();
            raw.texture = lr._rt;
            Ui.Place(raw.rectTransform, new Vector2(0f, 0.5f), new Vector2(60, -20), new Vector2(440, 660), new Vector2(0f, 0.5f));
            lr._name = Ui.Input("Name", t, "YOUR NAME", 40, 16);
            Ui.Place((RectTransform)lr._name.transform, new Vector2(0f, 0f), new Vector2(60, 40), new Vector2(440, 90), new Vector2(0f, 0f));
            lr._name.text = ProfileStore.Current.Name;
            lr._name.onEndEdit.AddListener(v => { ProfileStore.Rename(v); lr._name.text = ProfileStore.Current.Name; });

            // Tabs.
            var tabs = Ui.Rect("Tabs", t);
            Ui.Place(tabs, new Vector2(0f, 1f), new Vector2(560, -130), new Vector2(980, 90), new Vector2(0f, 1f));
            Ui.HStack(tabs, 12);
            foreach (var (slot, label) in Tabs)
            {
                var s = slot;
                lr._tabButtons.Add(Ui.Button(label, tabs, label, new Color(0.25f, 0.28f, 0.4f), () => { lr._slot = s; lr.Refresh(); }, 32));
            }

            lr._wallet = Ui.Text("Wallet", t, "", 34, Palette.Gold, TextAnchor.MiddleRight);
            Ui.Place(lr._wallet.rectTransform, new Vector2(1f, 1f), new Vector2(-60, -60), new Vector2(600, 50), new Vector2(1f, 1f));

            var grid = Ui.Rect("Grid", t);
            Ui.Place(grid, new Vector2(0f, 1f), new Vector2(560, -240), new Vector2(980, 480), new Vector2(0f, 1f));
            var g = grid.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(310, 110);
            g.spacing = new Vector2(25, 20);
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = 3;
            lr._grid = grid;

            var back = Ui.Button("Back", t, "DONE", new Color(0.2f, 0.75f, 0.35f), onBack, 44);
            Ui.Place((RectTransform)back.transform, new Vector2(1f, 0f), new Vector2(-60, 40), new Vector2(360, 100), new Vector2(1f, 0f));
            lr.BuildRig();
            lr.Refresh();
            return lr;
        }

        private void BuildRig()
        {
            _rig = new GameObject("LockerPreviewRig").transform;
            _rig.position = new Vector3(0f, -300f, 0f);
            var camGo = new GameObject("LockerCamera");
            camGo.transform.SetParent(_rig, false);
            camGo.transform.localPosition = new Vector3(0f, 1.3f, 4.2f);
            camGo.transform.localRotation = Quaternion.Euler(8f, 180f, 0f);
            _cam = camGo.AddComponent<Camera>();
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0.12f, 0.17f, 0.32f, 1f);
            _cam.cullingMask = 1 << PreviewLayer;
            _cam.targetTexture = _rt;
            _cam.fieldOfView = 34f;
            var floor = Shapes.MeshObject("Floor", _rig, Shapes.Disc(1.4f), Mat.Lit(new Color(0.3f, 0.35f, 0.5f), 0.4f));
            floor.layer = PreviewLayer;
            var main = Camera.main;
            if (main != null) main.cullingMask &= ~(1 << PreviewLayer);
        }

        private void RebuildPreview()
        {
            if (_preview != null) Destroy(_preview.gameObject);
            _preview = FootballerView.Create(null, 0, Team.Blue, ProfileStore.Current.Loadout, _rig);
            foreach (var tr in _preview.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = PreviewLayer;
        }

        private void OnEnable()
        {
            if (_cam != null) _cam.enabled = true;
            if (_name != null) _name.text = ProfileStore.Current.Name;
            Refresh();
        }

        private void OnDisable()
        {
            if (_cam != null) _cam.enabled = false;
        }

        private void OnDestroy()
        {
            if (_rig != null) Destroy(_rig.gameObject);
            if (_rt != null) _rt.Release();
        }

        private void Refresh()
        {
            if (_grid == null) return;
            var p = ProfileStore.Current;
            _wallet.text = $"LEVEL {p.Level}   ·   {p.Coins} COINS";
            for (int i = 0; i < Tabs.Length; i++)
                _tabButtons[i].GetComponent<Image>().color = Tabs[i].slot == _slot ? new Color(0.2f, 0.55f, 1f) : new Color(0.25f, 0.28f, 0.4f);
            for (int i = _grid.childCount - 1; i >= 0; i--) Destroy(_grid.GetChild(i).gameObject);
            byte equipped = CosmeticCatalog.Equipped(p.Loadout, _slot);
            foreach (var item in CosmeticCatalog.InSlot(_slot))
            {
                var it = item;
                bool unlocked = CosmeticCatalog.IsUnlocked(p, it);
                bool on = it.Index == equipped;
                string sub = on ? "EQUIPPED" : unlocked ? "TAP TO WEAR" : it.Price > 0 ? $"LEVEL {it.Level} or {it.Price} COINS" : $"LEVEL {it.Level}";
                Color col = on ? new Color(0.2f, 0.7f, 0.35f) : unlocked ? new Color(0.25f, 0.3f, 0.45f) : CosmeticCatalog.CanBuy(p, it) ? new Color(0.75f, 0.5f, 0.15f) : new Color(0.2f, 0.2f, 0.26f);
                var b = Ui.Button(it.Name, _grid, "", col, () => Choose(it), 30);
                var label = b.GetComponentInChildren<Text>();
                label.text = $"{it.Name.ToUpper()}\n<size=22>{sub}</size>";
                label.supportRichText = true;
            }
            RebuildPreview();
        }

        private void Choose(CosmeticItem item)
        {
            var p = ProfileStore.Current;
            if (!CosmeticCatalog.IsUnlocked(p, item))
            {
                if (!CosmeticCatalog.Buy(p, item)) return;
                AudioDirector.Instance?.PlayRoar();
            }
            CosmeticCatalog.Equip(p, item);
            ProfileStore.Save();
            Refresh();
        }
    }
}
