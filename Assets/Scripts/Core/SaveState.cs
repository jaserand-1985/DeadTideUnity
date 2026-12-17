using System;
using System.Collections.Generic;
using System.Text;

namespace DeadTide.Core
{
    [Serializable]
    public sealed class SaveData
    {
        public int RunLevel = 1;
        public int StandLevel = 1;
        public int Coins = 0;
        public int DmgUpgrade = 0;
        public int RateUpgrade = 0;
        public int RecruitsUpgrade = 0;
        public int ScavengerUpgrade = 0;
        public string SelectedMap = "auto";
        public WeaponId SelectedWeapon = WeaponId.Rifle;
        public GameMode SelectedMode = GameMode.Run;
        public GraphicsTier GraphicsTier = GraphicsTier.High;
        public bool GoreEnabled = true;
        public bool TacticalBlueSquad = true;
        public bool FirstPersonBossEnabled = true;
        public Dictionary<string, int> FailCounts = new Dictionary<string, int>();
        public HashSet<string> SeenHints = new HashSet<string>();

        public int ActiveLevel => SelectedMode == GameMode.LastStand ? StandLevel : RunLevel;

        public string FailKey(int level, GameMode mode) => mode == GameMode.LastStand ? $"s{level}" : level.ToString();

        public int GetFails(int level, GameMode mode) => FailCounts.TryGetValue(FailKey(level, mode), out int v) ? v : 0;

        public void RecordFail(int level, GameMode mode)
        {
            string k = FailKey(level, mode);
            FailCounts[k] = GetFails(level, mode) + 1;
        }

        public void ClearFails(int level, GameMode mode)
        {
            FailCounts.Remove(FailKey(level, mode));
        }

        public float DamageMultiplier => (float)Math.Pow(1.20, DmgUpgrade);
        public float FireRatePerSoldier => (float)(3.4 * Math.Pow(1.10, RateUpgrade));
        public int StartingSoldiers => 3 + RecruitsUpgrade;
        public float CoinMultiplier => 1f + 0.25f * ScavengerUpgrade;

        public int GetUpgradeRank(UpgradeId id)
        {
            switch (id)
            {
                case UpgradeId.Firepower: return DmgUpgrade;
                case UpgradeId.FireRate: return RateUpgrade;
                case UpgradeId.Recruits: return RecruitsUpgrade;
                case UpgradeId.Scavenger: return ScavengerUpgrade;
                default: return 0;
            }
        }

        public bool TryBuyUpgrade(UpgradeId id)
        {
            int rank = GetUpgradeRank(id);
            int cost = GameCatalog.UpgradeCost(id, rank);
            if (Coins < cost) return false;
            Coins -= cost;
            switch (id)
            {
                case UpgradeId.Firepower: DmgUpgrade++; break;
                case UpgradeId.FireRate: RateUpgrade++; break;
                case UpgradeId.Recruits: RecruitsUpgrade++; break;
                case UpgradeId.Scavenger: ScavengerUpgrade++; break;
            }
            return true;
        }

        public void ResetNewGame()
        {
            RunLevel = 1;
            StandLevel = 1;
            Coins = 0;
            DmgUpgrade = 0;
            RateUpgrade = 0;
            RecruitsUpgrade = 0;
            ScavengerUpgrade = 0;
            SelectedWeapon = WeaponId.Rifle;
            FailCounts.Clear();
            SeenHints.Clear();
        }

        public string ToJsonString()
        {
            var sb = new StringBuilder();
            sb.Append("{\n");
            sb.AppendFormat("  \"runLevel\": {0},\n", RunLevel);
            sb.AppendFormat("  \"standLevel\": {0},\n", StandLevel);
            sb.AppendFormat("  \"coins\": {0},\n", Coins);
            sb.AppendFormat("  \"dmgUpgrade\": {0},\n", DmgUpgrade);
            sb.AppendFormat("  \"rateUpgrade\": {0},\n", RateUpgrade);
            sb.AppendFormat("  \"recruitsUpgrade\": {0},\n", RecruitsUpgrade);
            sb.AppendFormat("  \"scavengerUpgrade\": {0},\n", ScavengerUpgrade);
            sb.AppendFormat("  \"selectedMap\": \"{0}\",\n", Escape(SelectedMap));
            sb.AppendFormat("  \"selectedWeapon\": {0},\n", (int)SelectedWeapon);
            sb.AppendFormat("  \"selectedMode\": {0},\n", (int)SelectedMode);
            sb.AppendFormat("  \"graphicsTier\": {0},\n", (int)GraphicsTier);
            sb.AppendFormat("  \"goreEnabled\": {0},\n", GoreEnabled ? "true" : "false");
            sb.AppendFormat("  \"tacticalBlueSquad\": {0},\n", TacticalBlueSquad ? "true" : "false");
            sb.AppendFormat("  \"firstPersonBossEnabled\": {0}\n", FirstPersonBossEnabled ? "true" : "false");
            sb.Append("}\n");
            return sb.ToString();
        }

        public static SaveData FromJsonString(string json)
        {
            var data = new SaveData();
            if (string.IsNullOrWhiteSpace(json)) return data;
            if (TryReadInt(json, "runLevel", out int rl)) data.RunLevel = Math.Max(1, rl);
            if (TryReadInt(json, "standLevel", out int sl)) data.StandLevel = Math.Max(1, sl);
            if (TryReadInt(json, "coins", out int c)) data.Coins = Math.Max(0, c);
            if (TryReadInt(json, "dmgUpgrade", out int du)) data.DmgUpgrade = Math.Max(0, du);
            if (TryReadInt(json, "rateUpgrade", out int ru)) data.RateUpgrade = Math.Max(0, ru);
            if (TryReadInt(json, "recruitsUpgrade", out int rcu)) data.RecruitsUpgrade = Math.Max(0, rcu);
            if (TryReadInt(json, "scavengerUpgrade", out int scu)) data.ScavengerUpgrade = Math.Max(0, scu);
            if (TryReadString(json, "selectedMap", out string map)) data.SelectedMap = map;
            if (TryReadInt(json, "selectedWeapon", out int w) && w >= 0 && w <= 3) data.SelectedWeapon = (WeaponId)w;
            if (TryReadInt(json, "selectedMode", out int m) && m >= 0 && m <= 1) data.SelectedMode = (GameMode)m;
            if (TryReadInt(json, "graphicsTier", out int g) && g >= 0 && g <= 3) data.GraphicsTier = (GraphicsTier)g;
            if (TryReadBool(json, "goreEnabled", out bool gore)) data.GoreEnabled = gore;
            if (TryReadBool(json, "tacticalBlueSquad", out bool blue)) data.TacticalBlueSquad = blue;
            if (TryReadBool(json, "firstPersonBossEnabled", out bool fps)) data.FirstPersonBossEnabled = fps;
            return data;
        }

        private static string Escape(string s) => string.IsNullOrEmpty(s) ? "" : s.Replace("\\", "\\\\").Replace("\"", "\\\"");

        private static bool TryReadInt(string json, string key, out int value)
        {
            value = 0;
            if (!TryExtractToken(json, key, out string token)) return false;
            return int.TryParse(token, out value);
        }

        private static bool TryReadBool(string json, string key, out bool value)
        {
            value = false;
            if (!TryExtractToken(json, key, out string token)) return false;
            if (token == "true") { value = true; return true; }
            if (token == "false") { value = false; return true; }
            return false;
        }

        private static bool TryReadString(string json, string key, out string value)
        {
            value = "";
            string needle = $"\"{key}\"";
            int k = json.IndexOf(needle, StringComparison.Ordinal);
            if (k < 0) return false;
            int colon = json.IndexOf(':', k + needle.Length);
            if (colon < 0) return false;
            int q1 = json.IndexOf('"', colon + 1);
            if (q1 < 0) return false;
            int q2 = json.IndexOf('"', q1 + 1);
            if (q2 < 0) return false;
            value = json.Substring(q1 + 1, q2 - q1 - 1);
            return true;
        }

        private static bool TryExtractToken(string json, string key, out string token)
        {
            token = "";
            string needle = $"\"{key}\"";
            int k = json.IndexOf(needle, StringComparison.Ordinal);
            if (k < 0) return false;
            int colon = json.IndexOf(':', k + needle.Length);
            if (colon < 0) return false;
            int i = colon + 1;
            while (i < json.Length && char.IsWhiteSpace(json[i])) i++;
            int start = i;
            while (i < json.Length && !char.IsWhiteSpace(json[i]) && json[i] != ',' && json[i] != '}') i++;
            if (i <= start) return false;
            token = json.Substring(start, i - start).Trim();
            return true;
        }
    }
}
