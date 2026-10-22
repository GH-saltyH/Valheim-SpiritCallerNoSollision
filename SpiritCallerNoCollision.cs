using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;

namespace SaltyH.SpiritCallerNoCollision
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public sealed class SpiritCallerNoCollision : BaseUnityPlugin
    {
        public const string PluginGuid = "saltyh.spiritcallernocollision";
        public const string PluginName = "SpiritCallerNoCollision";
        public const string PluginVersion = "1.1.0";

        private ConfigEntry<bool> _enabled;
        private ConfigEntry<bool> _ignorePlayerCollision;
        private ConfigEntry<bool> _ignoreSpiritCollision;
        private ConfigEntry<float> _scanInterval;
        private float _nextScan;

        private static readonly HashSet<string> SpiritPrefabNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Bjorn_spiritcaller", "Moose_spiritcaller",
            "Wolf_spiritcaller", "Boar_spiritcaller"
        };

        private struct Pair
        {
            public Collider A;
            public Collider B;
        }

        private sealed class SpiritBody
        {
            public Collider[] Colliders;
        }

        // Canonical, order-independent collider pair keys. One pair is ignored only once.
        private readonly Dictionary<ulong, Pair> _ignored = new Dictionary<ulong, Pair>();
        private readonly HashSet<ulong> _seen = new HashSet<ulong>();
        private readonly List<ulong> _remove = new List<ulong>();
        private readonly List<SpiritBody> _spirits = new List<SpiritBody>();
        private readonly List<Collider[]> _players = new List<Collider[]>();

        private void Awake()
        {
            _enabled = Config.Bind("General", "Enabled", true,
                "Enable collision filtering for Spirit Caller summons.");
            _ignorePlayerCollision = Config.Bind("Collision", "IgnorePlayerCollision", true,
                "Allow all players to pass through Spirit Caller summons.");
            _ignoreSpiritCollision = Config.Bind("Collision", "IgnoreSpiritCollision", true,
                "Allow Spirit Caller summons to pass through other Spirit Caller summons.");
            _scanInterval = Config.Bind("Advanced", "ScanIntervalSeconds", 1f,
                new ConfigDescription("Interval (seconds) for finding new summons and players.",
                    new AcceptableValueRange<float>(0.2f, 5f)));

            _enabled.SettingChanged += OnSettingChanged;
            _ignorePlayerCollision.SettingChanged += OnSettingChanged;
            _ignoreSpiritCollision.SettingChanged += OnSettingChanged;
            _scanInterval.SettingChanged += OnSettingChanged;
            Logger.LogInfo("SpiritCallerNoCollision v" + PluginVersion + " initialized.");
        }

        private void OnSettingChanged(object sender, EventArgs e)
        {
            // Scan on next Update, removing only pairs no longer requested.
            _nextScan = 0f;
            if (!_enabled.Value || (!_ignorePlayerCollision.Value && !_ignoreSpiritCollision.Value))
                RestoreAll();
        }

        private void Update()
        {
            if (!_enabled.Value || (!_ignorePlayerCollision.Value && !_ignoreSpiritCollision.Value)) return;
            if (Time.unscaledTime < _nextScan) return;
            _nextScan = Time.unscaledTime + _scanInterval.Value;
            Scan();
        }

        private void Scan()
        {
            _spirits.Clear();
            _players.Clear();
            _seen.Clear();

            // Unsorted discovery avoids the deprecated FindObjectsOfType sorting cost.
            Character[] characters = UnityEngine.Object.FindObjectsByType<Character>(FindObjectsSortMode.None);
            foreach (Character character in characters)
            {
                if (character == null || !IsSpirit(character.gameObject)) continue;
                _spirits.Add(new SpiritBody
                {
                    Colliders = character.GetComponentsInChildren<Collider>(false)
                });
            }

            if (_ignorePlayerCollision.Value && _spirits.Count > 0)
            {
                Player[] players = UnityEngine.Object.FindObjectsByType<Player>(FindObjectsSortMode.None);
                foreach (Player player in players)
                    if (player != null)
                        _players.Add(player.GetComponentsInChildren<Collider>(false));

                foreach (SpiritBody spirit in _spirits)
                    foreach (Collider[] playerColliders in _players)
                        IgnorePairs(playerColliders, spirit.Colliders);
            }

            if (_ignoreSpiritCollision.Value)
            {
                // Different summoned characters only. Never ignore colliders within the same body.
                for (int i = 0; i < _spirits.Count; i++)
                    for (int j = i + 1; j < _spirits.Count; j++)
                        IgnorePairs(_spirits[i].Colliders, _spirits[j].Colliders);
            }

            // Undo stale pairs, including ones from a disabled collision category.
            _remove.Clear();
            foreach (KeyValuePair<ulong, Pair> kv in _ignored)
            {
                if (_seen.Contains(kv.Key) && kv.Value.A != null && kv.Value.B != null) continue;
                if (kv.Value.A != null && kv.Value.B != null)
                    Physics.IgnoreCollision(kv.Value.A, kv.Value.B, false);
                _remove.Add(kv.Key);
            }
            foreach (ulong key in _remove) _ignored.Remove(key);
        }

        private void IgnorePairs(Collider[] first, Collider[] second)
        {
            foreach (Collider a in first)
            {
                if (a == null || !a.enabled || a.isTrigger || !a.gameObject.activeInHierarchy) continue;
                foreach (Collider b in second)
                {
                    if (b == null || !b.enabled || b.isTrigger || !b.gameObject.activeInHierarchy || a == b) continue;
                    ulong key = MakeKey(a.GetInstanceID(), b.GetInstanceID());
                    _seen.Add(key);
                    if (_ignored.ContainsKey(key)) continue;
                    Physics.IgnoreCollision(a, b, true);
                    _ignored.Add(key, new Pair { A = a, B = b });
                }
            }
        }

        private static bool IsSpirit(GameObject go)
        {
            string name = go.name;
            const string clone = "(Clone)";
            if (name.EndsWith(clone, StringComparison.Ordinal))
                name = name.Substring(0, name.Length - clone.Length);
            return SpiritPrefabNames.Contains(name);
        }

        private static ulong MakeKey(int a, int b)
        {
            uint x = (uint)a;
            uint y = (uint)b;
            if (x > y) { uint swap = x; x = y; y = swap; }
            return ((ulong)x << 32) | y;
        }

        private void RestoreAll()
        {
            foreach (Pair pair in _ignored.Values)
                if (pair.A != null && pair.B != null)
                    Physics.IgnoreCollision(pair.A, pair.B, false);
            _ignored.Clear();
            _seen.Clear();
            _remove.Clear();
            _spirits.Clear();
            _players.Clear();
        }

        private void OnDestroy()
        {
            RestoreAll();
            _enabled.SettingChanged -= OnSettingChanged;
            _ignorePlayerCollision.SettingChanged -= OnSettingChanged;
            _ignoreSpiritCollision.SettingChanged -= OnSettingChanged;
            _scanInterval.SettingChanged -= OnSettingChanged;
        }
    }
}
