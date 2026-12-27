// IT 产业重构 ITRestructure —— 城市天际线1 mod（为本机 1.21.2-f5 写，2026-12-27）
//
// 用户定的设计（2026-12-27，对比表见事项 docs\办公收入对比表_IT产业重构_20261227.html）：
//   金融 = 纯挣钱，靠证券交易所 + 国际贸易大厦两座大厦；IT = 人多（同样的地，人是金融 3 级的 2 倍），每块地收入是金融的 1.5 倍、还产货物，
//   但没有大厦加成，所以叠满之后不如金融。传统办公、学历配比、IT 的货物和送货、开工率（交给缺人停工 mod）全部保持原版。
//
// 原版机制（反编译 _ALL.cs 核过）：
//   · 岗位：OfficeBuildingAI.CalculateWorkplaceCount（51731）按占地格算，不看楼高。传统/金融（ItemClass.isOfficeGeneric 包含金融，262402）
//     每格 50/110/170，IT 每格 55（学历 0/10/40/50）。BuildingLoaded（61239）和 SimulationStepActive（61498）每次都重算并 EnsureCitizenUnits，
//     所以改了岗位数，老楼读档后自动补名额、再招人，不用另写逻辑。
//   · 收入基数：OfficeBuildingAI.GetConsumptionRates（51855 起）的 incomeAccumulation：传统/金融 140/200/300，IT 260，再按 productionRate 缩放。
//     金融走的是传统那一支（代码里另一套金融数值永远执行不到）。
//   · 两座大厦：证券交易所 StockExchangeAI（70430，m_taxBonus 默认 10、半径 500）和国际贸易大厦 InternationalTradeBuildingAI（44474，半径 500，
//     只在 StockExchangeAI.taxBonus > 0 时出光环）都往 ImmaterialResourceManager 的 TaxBonus 资源里加；AddResource（257816）对 TaxBonus 每格封顶 100，
//     所以两座是**重叠**：都罩着也只有 100 = +10 个税率点。金融楼收税时（51176）收入 × (税率 + local×taxBonus×0.01) ÷ 税率；满意度按真实税率算（51260）。
//
// 本 mod 只调原版的数，不自己写光环：
//   1. CalculateWorkplaceCount 后缀：IT 每格岗位 55 → 设置值（默认 340），照原版公式和学历比例重算。
//   2. GetConsumptionRates 后缀：IT 收入基数 260 → 默认 750；金融 1/2/3 级 140/200/300 → 默认 233/333/500（按比例乘，保留原版的 productionRate 缩放）。
//   3. 证券交易所 prefab 的 m_taxBonus 10 → 默认 20（每座 +20 个税率点；贸易大厦借用同一个点数，原版如此）。
//   4. 「两座叠加」：Transpiler 把 AddResource 里 TaxBonus 的封顶 100 换成 200，两座都满额时 local = 200 → 两份点数相加。
//   0.1.1（用户 12-27「覆盖的话就还尊重原来的逻辑……两个 15%，覆盖面也都是 15%」）：默认改回原版重叠（叠加开关默认关），每座 20 → 15 个点；
//      两座都罩着也只算一份 15。叠加开关保留，想要相加再打开。
//   0.1.2（用户 12-27「还是改成累加吧……都能累加了，那就变成 10% 就行」）：叠加默认开，每座 10 个点（= 原版点数），两座都罩着 +20。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;
using System.Xml.Serialization;
using CitiesHarmony.API;
using ColossalFramework;
using ColossalFramework.IO;
using ColossalFramework.Math;
using ColossalFramework.UI;
using HarmonyLib;
using ICities;
using UnityEngine;

namespace ITRestructure
{
    static class UIx
    {
        static void Split(string s, out string main, out string tip)
        {
            int i = s.IndexOf('（'); if (i < 0) i = s.IndexOf('(');
            if (i > 0) { main = s.Substring(0, i).TrimEnd(); tip = s.Substring(i).Trim('（', '）', '(', ')', ' '); } else { main = s; tip = ""; }
        }
        static void Wide(UILabel l) { if (l == null) return; l.wordWrap = false; l.autoSize = true; }
        public static object Slider(UIHelperBase g, string label, float min, float max, float step, float val, OnValueChanged cb)
        {
            string main, tip; Split(label, out main, out tip);
            string fmt = step < 0.1f ? "0.00" : step < 1f ? "0.0" : "0";
            UILabel lbl = null;
            var sl = g.AddSlider(main, min, max, step, val, v => { cb(v); if (lbl != null) lbl.text = main + "　【" + v.ToString(fmt) + "】"; }) as UISlider;
            if (sl != null)
            {
                sl.tooltip = tip.Length > 0 ? tip : main;
                lbl = sl.parent != null ? sl.parent.Find<UILabel>("Label") : null;
                if (lbl != null) { Wide(lbl); lbl.text = main + "　【" + val.ToString(fmt) + "】"; lbl.tooltip = sl.tooltip; }
            }
            return sl;
        }
        public static object Check(UIHelperBase g, string label, bool val, OnCheckChanged cb)
        {
            string main, tip; Split(label, out main, out tip);
            var c = g.AddCheckbox(main, val, cb) as UICheckBox;
            if (c != null) { if (tip.Length > 0) c.tooltip = tip; Wide(c.label); }
            return c;
        }
    }

    public class Mod : IUserMod
    {
        public const string Version = "0.1.2";
        public string Name => "IT 产业重构 ITRestructure 0.1.2";
        public string Description => "IT 办公人更多、每块地更挣钱；金融靠证券交易所和国际贸易大厦两座大厦叠加加税，叠满后最挣钱。传统办公不变。";
        static Settings s => Settings.I;

        public void OnEnabled() { Settings.Load(); HarmonyHelper.DoOnHarmonyReady(Patches.Apply); }
        public void OnDisabled() { Towers.Restore(); if (HarmonyHelper.IsHarmonyInstalled) Patches.Remove(); }

        static void Sv(string key, object val) { Settings.Save(); Towers.Apply(); Trace.E("setting_change", "\"key\":" + Trace.S(key) + ",\"value\":" + Trace.S(Convert.ToString(val, CultureInfo.InvariantCulture))); }

        public void OnSettingsUI(UIHelperBase helper)
        {
            var g = helper.AddGroup("IT 产业重构（改完即时生效；岗位数读档后对所有老楼生效）");
            UIx.Check(g, "启用（关掉 = 全部回到原版数值）", s.Enabled, b => { s.Enabled = b; Sv("Enabled", b); });

            var it = helper.AddGroup("IT 集群（没有大厦加成；学历配比、货物、送货保持原版）");
            UIx.Slider(it, "IT 每格岗位数 ÷100（默认 340：4×4 的楼约 54 人，是金融 3 级 27 人的 2 倍；原版 55 ≈ 9 人）", 55f, 800f, 5f, s.ItWorkPerCell, v => { s.ItWorkPerCell = v; Sv("ItWorkPerCell", v); });
            UIx.Slider(it, "IT 收入基数（默认 750：同样的地是金融 3 级 500 的 1.5 倍；原版 260）", 100f, 2000f, 10f, s.ItIncome, v => { s.ItIncome = v; Sv("ItIncome", v); });

            var fin = helper.AddGroup("金融办公（岗位、学历保持原版，只调收入）");
            UIx.Slider(fin, "金融 1 级收入基数（默认 233；原版 140，和传统办公一样）", 50f, 1500f, 1f, s.FinIncomeL1, v => { s.FinIncomeL1 = v; Sv("FinIncomeL1", v); });
            UIx.Slider(fin, "金融 2 级收入基数（默认 333；原版 200）", 50f, 1500f, 1f, s.FinIncomeL2, v => { s.FinIncomeL2 = v; Sv("FinIncomeL2", v); });
            UIx.Slider(fin, "金融 3 级收入基数（默认 500；原版 300）", 50f, 1500f, 1f, s.FinIncomeL3, v => { s.FinIncomeL3 = v; Sv("FinIncomeL3", v); });

            var tw = helper.AddGroup("两座大厦（证券交易所、国际贸易大厦；光环范围、距离衰减按原版）");
            UIx.Slider(tw, "每座大厦给金融楼加几个税率点（默认 10，和原版一样；原版 10。贸易大厦借用这个点数，城里要有证券交易所它才起作用，原版如此）", 0f, 60f, 1f, s.TaxPoints, v => { s.TaxPoints = v; Sv("TaxPoints", v); });
            UIx.Check(tw, "两座大厦叠加（默认开：两座都罩着就是两份点数相加，每座 10 → 共 +20；关 = 原版重叠，只算一份）", s.Stack, b => { s.Stack = b; Sv("Stack", b); });

            var o = helper.AddGroup("其他");
            o.AddButton("恢复默认数值", () => { Settings.I = new Settings(); Settings.Save(); Towers.Apply(); Trace.E("setting_change", "\"key\":\"reset_defaults\""); Debug.Log("[ITRestructure] 已恢复默认值，重开设置页可看到新数值"); });
            o.AddButton("把本周办公收入写进日志", () => Diag.Request = true);
        }
    }

    public class Settings
    {
        public bool Enabled = true, Stack = true;
        public float ItWorkPerCell = 340f, ItIncome = 750f, FinIncomeL1 = 233f, FinIncomeL2 = 333f, FinIncomeL3 = 500f, TaxPoints = 10f;
        public int SettingsVersion = 3;
        public static Settings I = new Settings();
        static string FilePath => Path.Combine(DataLocation.localApplicationData, "ITRestructure.xml");
        public static void Load()
        {
            try { if (File.Exists(FilePath)) using (var r = new StreamReader(FilePath)) I = (Settings)new XmlSerializer(typeof(Settings)).Deserialize(r); }
            catch (Exception e) { Debug.LogWarning("[ITRestructure] 读设置失败，用默认值: " + e.Message); I = new Settings(); }
            // 设置迁移 1 → 2（0.1.1）：用户没动过的才换 —— 每座点数 20 → 15，叠加 开 → 关（改回原版重叠）
            if (I.SettingsVersion < 2)
            {
                var log = new List<string>();
                if (Mathf.Approximately(I.TaxPoints, 20f)) { I.TaxPoints = 15f; log.Add("每座点数 20→15"); }
                if (I.Stack) { I.Stack = false; log.Add("叠加 开→关"); }
                I.SettingsVersion = 2; Save();
                Debug.Log("[ITRestructure] 设置迁移 v1→v2：" + (log.Count > 0 ? string.Join("；", log.ToArray()) : "无改动"));
            }
            // 设置迁移 2 → 3（0.1.2）：每座点数 15 → 10，叠加 关 → 开（用户没动过的才换）
            if (I.SettingsVersion < 3)
            {
                var log = new List<string>();
                if (Mathf.Approximately(I.TaxPoints, 15f)) { I.TaxPoints = 10f; log.Add("每座点数 15→10"); }
                if (!I.Stack) { I.Stack = true; log.Add("叠加 关→开"); }
                I.SettingsVersion = 3; Save();
                Debug.Log("[ITRestructure] 设置迁移 v2→v3：" + (log.Count > 0 ? string.Join("；", log.ToArray()) : "无改动"));
            }
        }
        public static void Save()
        {
            try { using (var w = new StreamWriter(FilePath)) new XmlSerializer(typeof(Settings)).Serialize(w, I); }
            catch (Exception e) { Debug.LogWarning("[ITRestructure] 存设置失败: " + e.Message); }
        }
        public string Json() => string.Format(CultureInfo.InvariantCulture,
            "\"enabled\":{0},\"stack\":{1},\"it_work_per_cell\":{2},\"it_income\":{3},\"fin_income\":[{4},{5},{6}],\"tax_points\":{7}",
            Enabled ? "true" : "false", Stack ? "true" : "false", ItWorkPerCell, ItIncome, FinIncomeL1, FinIncomeL2, FinIncomeL3, TaxPoints);
    }

    static class Patches
    {
        const string Id = "kiro.itrestructure";
        static bool done; public static int Ok, Fail; public static readonly List<string> Failed = new List<string>();
        public static bool CapPatched;

        public static void Apply()
        {
            if (done) return;
            var h = new Harmony(Id); Ok = Fail = 0; Failed.Clear();
            void P(Type t, string name, Type[] args, string method)
            {
                try
                {
                    BindingFlags BF = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
                    var m = args == null ? t.GetMethod(name, BF) : t.GetMethod(name, BF, null, args, null);
                    if (m == null) throw new Exception("找不到方法");
                    var hm = new HarmonyMethod(typeof(Patches).GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic));
                    if (method.EndsWith("Post")) h.Patch(m, null, hm); else h.Patch(m, hm);
                    Ok++;
                }
                catch (Exception e) { Fail++; Failed.Add(t.Name + "." + name); Debug.LogWarning($"[ITRestructure] 补丁失败 {t.Name}.{name}: {e.Message}"); }
            }
            P(typeof(OfficeBuildingAI), "CalculateWorkplaceCount", null, nameof(WorkplacePost));
            P(typeof(OfficeBuildingAI), "GetConsumptionRates", null, nameof(IncomePost));
            // 两座叠加：ImmaterialResourceManager.AddResource(Resource, int, Vector3, float)（257816）里 TaxBonus 的封顶 100
            try
            {
                var m = typeof(ImmaterialResourceManager).GetMethod("AddResource", BindingFlags.Instance | BindingFlags.Public, null,
                    new[] { typeof(ImmaterialResourceManager.Resource), typeof(int), typeof(Vector3), typeof(float) }, null);
                if (m == null) throw new Exception("找不到 AddResource(Resource,int,Vector3,float)");
                h.Patch(m, null, null, new HarmonyMethod(typeof(Patches).GetMethod(nameof(CapTranspiler), BindingFlags.Static | BindingFlags.NonPublic)));
                if (!CapPatched) throw new Exception("没找到 TaxBonus 封顶 100 这条指令（游戏版本变了？）");
                Ok++;
            }
            catch (Exception e) { Fail++; Failed.Add("ImmaterialResourceManager.AddResource"); Debug.LogWarning("[ITRestructure] 补丁失败 AddResource: " + e.Message + "（两座大厦叠加不可用，按原版重叠）"); }
            done = true;
            Debug.Log($"[ITRestructure] Patching result: {(Fail == 0 ? "Success" : "Partial")}，成功 {Ok}，失败 {Fail}{(Fail > 0 ? "（" + string.Join("、", Failed.ToArray()) + "）" : "")}");
        }
        public static void Remove() { if (done) { new Harmony(Id).UnpatchAll(Id); done = false; CapPatched = false; } }

        // 把 TaxBonus 分支里第一条 ldc.i4.s 100（maxRate = 100）换成 TaxCap()
        static IEnumerable<CodeInstruction> CapTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            var cap = typeof(Patches).GetMethod(nameof(TaxCap), BindingFlags.Static | BindingFlags.Public);
            foreach (var ci in instructions)
            {
                if (!CapPatched && ci.opcode == OpCodes.Ldc_I4_S && ci.operand != null && Convert.ToInt32(ci.operand) == 100)
                {
                    CapPatched = true;
                    yield return new CodeInstruction(OpCodes.Call, cap) { labels = ci.labels, blocks = ci.blocks };
                    continue;
                }
                yield return ci;
            }
        }
        public static int TaxCap() => Settings.I.Enabled && Settings.I.Stack ? 200 : 100;

        // IT 岗位：照原版公式（每格 N ÷ 100，最少 2 个）和原版学历比例 0/10/40/50 重算；r 是原值拷贝，随机序列和原版一致
        static void WorkplacePost(OfficeBuildingAI __instance, Randomizer r, int width, int length, ref int level0, ref int level1, ref int level2, ref int level3)
        {
            try
            {
                var s = Settings.I; if (!s.Enabled) return;
                var c = __instance.m_info != null ? __instance.m_info.m_class : null; if (c == null || !c.isOfficeHightech) return;
                int num = Mathf.Max(200, width * length * Mathf.RoundToInt(Mathf.Clamp(s.ItWorkPerCell, 1f, 2000f)) + r.Int32(100u)) / 100;
                int a0 = 0, a1 = 10, a2 = 40, a3 = 50;
                int t = a0 + a1 + a2 + a3; level0 = (num * a0 + r.Int32((uint)t)) / t; num -= level0;
                t = a1 + a2 + a3; level1 = (num * a1 + r.Int32((uint)t)) / t; num -= level1;
                t = a2 + a3; level2 = (num * a2 + r.Int32((uint)t)) / t; num -= level2;
                level3 = num;
                Diag.ItCalls++;
            }
            catch (Exception e) { if (Diag.Errs++ < 10) Debug.LogWarning("[ITRestructure] 岗位计算出错（按原版）: " + e.Message); }
        }

        // 收入基数：在原版结果上按「新基数 ÷ 原版基数」等比放大（原版已经按 productionRate 缩放过）
        static void IncomePost(OfficeBuildingAI __instance, ItemClass.Level level, ref int incomeAccumulation)
        {
            try
            {
                var s = Settings.I; if (!s.Enabled || incomeAccumulation <= 0) return;
                var c = __instance.m_info != null ? __instance.m_info.m_class : null; if (c == null) return;
                float want, vanilla;
                if (c.isOfficeHightech) { want = s.ItIncome; vanilla = 260f; }
                else if (c.isOfficeFinancial)
                {
                    if (level == ItemClass.Level.Level1) { want = s.FinIncomeL1; vanilla = 140f; }
                    else if (level == ItemClass.Level.Level2) { want = s.FinIncomeL2; vanilla = 200f; }
                    else { want = s.FinIncomeL3; vanilla = 300f; }
                }
                else return;
                incomeAccumulation = Mathf.Max(0, Mathf.RoundToInt(incomeAccumulation * Mathf.Clamp(want, 0f, 5000f) / vanilla));
            }
            catch (Exception e) { if (Diag.Errs++ < 10) Debug.LogWarning("[ITRestructure] 收入计算出错（按原版）: " + e.Message); }
        }
    }

    // 证券交易所 prefab 的 m_taxBonus（每座加几个税率点）；先记原值，禁用 / 退出时还原
    static class Towers
    {
        static readonly Dictionary<StockExchangeAI, int> orig = new Dictionary<StockExchangeAI, int>();
        public static string VanillaReport = "";
        public static void Apply()
        {
            try
            {
                if (!Loading.Loaded) return;
                var sb = new StringBuilder();
                int n = PrefabCollection<BuildingInfo>.LoadedCount();
                for (uint i = 0; i < n; i++)
                {
                    var bi = PrefabCollection<BuildingInfo>.GetLoaded(i); var ai = bi != null ? bi.m_buildingAI as StockExchangeAI : null; if (ai == null) continue;
                    if (!orig.ContainsKey(ai)) { orig[ai] = ai.m_taxBonus; sb.Append(sb.Length > 0 ? "，" : "").Append(bi.name).Append(" 原版 ").Append(ai.m_taxBonus).Append(" 点，半径 ").Append(ai.m_taxBonusRadius.ToString("0")); }
                    ai.m_taxBonus = Settings.I.Enabled ? Mathf.RoundToInt(Mathf.Clamp(Settings.I.TaxPoints, 0f, 100f)) : orig[ai];
                }
                if (sb.Length > 0) VanillaReport = sb.ToString();
                // 静态 taxBonus 由交易所每个模拟步写回（_ALL.cs 70630），这里先写一次让改动立即生效
                if (StockExchangeAI.taxBonus > 0) foreach (var kv in orig) { StockExchangeAI.taxBonus = kv.Key.m_taxBonus; break; }
            }
            catch (Exception e) { Debug.LogWarning("[ITRestructure] 改证券交易所点数失败: " + e.Message); }
        }
        public static void Restore()
        {
            try { foreach (var kv in orig) kv.Key.m_taxBonus = kv.Value; if (StockExchangeAI.taxBonus > 0) foreach (var kv in orig) { StockExchangeAI.taxBonus = kv.Value; break; } }
            catch { }
            orig.Clear();
        }
    }

    public class Loading : LoadingExtensionBase
    {
        public static bool Loaded;
        public override void OnLevelLoaded(LoadMode mode)
        {
            Loaded = true; Towers.Apply(); Trace.Open();
            string game = ""; try { game = BuildConfig.applicationVersion; } catch { }
            Trace.E("session_start", $"\"version\":\"{Mod.Version}\",\"game\":{Trace.S(game)},\"mode\":{Trace.S(mode.ToString())},\"patch_ok\":{Patches.Ok},\"patch_fail\":{Patches.Fail},\"patch_failed\":{Trace.S(string.Join(",", Patches.Failed.ToArray()))},\"cap_patched\":{(Patches.CapPatched ? "true" : "false")},\"stock_exchange_prefabs\":{Trace.S(Towers.VanillaReport)},\"settings\":{{{Settings.I.Json()}}}");
            if (!Patches.CapPatched) Trace.E("anomaly", "\"what\":\"cap_not_patched\",\"note\":" + Trace.S("TaxBonus 封顶没改成功，两座大厦只能按原版重叠"));
            if (Towers.VanillaReport.Length == 0) Trace.E("anomaly", "\"what\":\"no_stock_exchange_prefab\",\"note\":" + Trace.S("没找到证券交易所的建筑数据（没装金融区 DLC？），大厦点数改不了"));
            Debug.Log($"[ITRestructure] 已就绪：证券交易所 {Towers.VanillaReport}；两座叠加 {(Patches.CapPatched ? "可用" : "不可用")}");
        }
        public override void OnLevelUnloading() { Trace.E("session_end"); Trace.Close(); Towers.Restore(); Loaded = false; }
    }

    // 每周（4096 帧，游戏界面的「每周」）一条收入诊断：原版 EconomyManager 的收支统计口径，加金融楼在光环里的情况
    public class Diag : ThreadingExtensionBase
    {
        public static volatile bool Request; public static int Errs; public static long ItCalls;
        float nextBeat, nextFlush;
        public override void OnAfterSimulationFrame()
        {
            if (!Loading.Loaded) return;
            try
            {
                uint f = Singleton<SimulationManager>.instance.m_currentFrameIndex;
                if ((f & 4095) != 0 && !Request) return;
                bool manual = Request; Request = false;
                var em = Singleton<EconomyManager>.instance;
                long Inc(ItemClass.Service sv, ItemClass.SubService sub) { long i, x; em.GetIncomeAndExpenses(sv, sub, ItemClass.Level.None, out i, out x); return i; }
                long com = Inc(ItemClass.Service.Commercial, ItemClass.SubService.None);
                long fin = Inc(ItemClass.Service.Office, ItemClass.SubService.OfficeFinancial), it = Inc(ItemClass.Service.Office, ItemClass.SubService.OfficeHightech), gen = Inc(ItemClass.Service.Office, ItemClass.SubService.OfficeGeneric);
                var bs = Singleton<BuildingManager>.instance.m_buildings.m_buffer; var irm = Singleton<ImmaterialResourceManager>.instance;
                int finN = 0, finAura = 0, finAura2 = 0, itN = 0, itWork = 0, itWorkVanilla = 0; long auraSum = 0;
                for (int b = 1; b < bs.Length; b++)
                {
                    if ((bs[b].m_flags & (Building.Flags.Created | Building.Flags.Deleted)) != Building.Flags.Created) continue;
                    var info = bs[b].Info; if (info == null || info.m_class == null || info.m_class.m_service != ItemClass.Service.Office) continue;
                    if (info.m_class.isOfficeFinancial)
                    {
                        finN++; int local; irm.CheckLocalResource(ImmaterialResourceManager.Resource.TaxBonus, bs[b].m_position, out local);
                        auraSum += local; if (local > 0) finAura++; if (local > 100) finAura2++;
                    }
                    else if (info.m_class.isOfficeHightech) { itN++; itWork += bs[b].Width * bs[b].Length; }
                }
                itWorkVanilla = itWork * 55 / 100; itWork = Mathf.RoundToInt(itWork * Settings.I.ItWorkPerCell / 100f);
                Trace.E("week", $"\"manual\":{(manual ? "true" : "false")},\"income_commercial\":{com},\"income_financial\":{fin},\"income_it\":{it},\"income_office_generic\":{gen},\"fin_buildings\":{finN},\"fin_in_aura\":{finAura},\"fin_in_two_auras\":{finAura2},\"fin_aura_avg\":{(finN > 0 ? auraSum / finN : 0)},\"stock_tax_bonus\":{StockExchangeAI.taxBonus},\"tax_cap\":{Patches.TaxCap()},\"it_buildings\":{itN},\"it_workplaces_est\":{itWork},\"it_workplaces_vanilla_est\":{itWorkVanilla},\"it_calls\":{ItCalls},\"errs\":{Errs}");
                Debug.Log($"[ITRestructure] 本周收入（原版收支统计口径）：商业 {com}，金融 {fin}，IT {it}，传统办公 {gen}；金融楼 {finN} 栋，在光环里 {finAura} 栋（两座都罩着 {finAura2} 栋），交易所点数 {StockExchangeAI.taxBonus}，封顶 {Patches.TaxCap()}；IT 楼 {itN} 栋，岗位约 {itWork}（原版约 {itWorkVanilla}）");
            }
            catch (Exception e) { if (Errs++ < 10) Debug.LogWarning("[ITRestructure] 诊断出错: " + e.Message); }
        }
        public override void OnUpdate(float realTimeDelta, float simulationTimeDelta)
        {
            if (!Loading.Loaded) return;
            float now = Time.realtimeSinceStartup;
            if (now >= nextFlush) { nextFlush = now + 2f; Trace.Flush(); }
            if (now >= nextBeat) { nextBeat = now + 60f; Trace.E("heartbeat", $"\"it_calls\":{ItCalls},\"errs\":{Errs},\"stock_tax_bonus\":{StockExchangeAI.taxBonus},\"tax_cap\":{Patches.TaxCap()}"); }
        }
    }

    // 行为追踪：%LOCALAPPDATA%\Colossal Order\Cities_Skylines\ITRestructureTrace\trace_<时间>.jsonl，真实时间每 2 秒刷盘（暂停也刷）
    static class Trace
    {
        static readonly object lk = new object(); static StreamWriter w; static readonly StringBuilder buf = new StringBuilder();
        public static void Open()
        {
            try
            {
                Close();
                var dir = Path.Combine(DataLocation.localApplicationData, "ITRestructureTrace"); Directory.CreateDirectory(dir);
                w = new StreamWriter(Path.Combine(dir, "trace_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".jsonl"), true, new UTF8Encoding(false));
            }
            catch (Exception e) { Debug.LogWarning("[ITRestructure] 打不开追踪文件: " + e.Message); w = null; }
        }
        public static void Close() { Flush(); lock (lk) { try { if (w != null) w.Close(); } catch { } w = null; } }
        public static void Flush() { lock (lk) { try { if (w != null && buf.Length > 0) { w.Write(buf.ToString()); w.Flush(); buf.Length = 0; } } catch { } } }
        public static void E(string ev, string body = "")
        {
            try
            {
                string head = "";
                if (Singleton<SimulationManager>.exists)
                {
                    var sm = Singleton<SimulationManager>.instance;
                    head = $"\"f\":{sm.m_currentFrameIndex},\"gt\":{S(sm.m_currentGameTime.ToString("yyyy-MM-dd HH:mm"))},\"dt\":{S(sm.m_currentDayTimeHour.ToString("00.00", CultureInfo.InvariantCulture))},";
                }
                string line = "{" + head + "\"rt\":" + Time.realtimeSinceStartup.ToString("0.00", CultureInfo.InvariantCulture) + ",\"e\":" + S(ev) + (body.Length > 0 ? "," + body : "") + "}\n";
                lock (lk) { if (w != null) buf.Append(line); }
            }
            catch { }
        }
        public static string S(string s)
        {
            if (s == null) return "\"\"";
            var sb = new StringBuilder("\"");
            foreach (char c in s)
            {
                if (c == '\\') sb.Append("\\\\"); else if (c == '"') sb.Append("\\\""); else if (c == '\n') sb.Append("\\n"); else if (c == '\r') sb.Append("\\r");
                else if (c < 32) sb.Append("\\u").Append(((int)c).ToString("x4")); else sb.Append(c);
            }
            return sb.Append('"').ToString();
        }
    }
}
