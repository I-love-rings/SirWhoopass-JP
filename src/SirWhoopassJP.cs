// Sir Whoopass: Immortal Death 日本語化プラグイン (BepInEx 5)
// - ゲーム内 Language に「日本語」(ja) を追加
// - translation_ja.json から日本語文字列テーブルを実行時に生成（未訳の項目は英語で表示）
// - BIZ UDPGothic を TextMeshPro のフォールバックフォントに追加
//   （日本語選択時は先頭＝最優先、それ以外は末尾＝言語一覧の「日本語」表示用）
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;

namespace SirWhoopassJP
{
    [BepInPlugin(GUID, "Sir Whoopass Japanese Localization", VERSION)]
    public class Plugin : BaseUnityPlugin
    {
        public const string GUID = "jp.patch.sirwhoopass.japanese";
        public const string VERSION = "1.0.1";
        public const string LocaleCode = "ja";

        internal static Plugin Instance;
        internal static ManualLogSource Log;

        private ConfigEntry<string> cfgTranslationFile;
        private ConfigEntry<string> cfgFontFile;
        private ConfigEntry<KeyboardShortcut> cfgReloadKey;

        internal static Locale JaLocale;
        internal static StringTable JaStringTable;
        internal static AssetTable JaAssetTable;

        private TMP_FontAsset jpFont;
        private Font jpUnityFont; // 旧 UI.Text 用（TextMeshPro のフォールバックが効かないため直接差し替える）
        private readonly Dictionary<UnityEngine.UI.Text, Font> origFonts = new Dictionary<UnityEngine.UI.Text, Font>();
        private bool jaActive;
        private float nextFontScan;
        private float nextTableCheck;
        private float refreshAt;
        private int refreshRound;
        private readonly KeyboardShortcut dumpKey = new KeyboardShortcut(KeyCode.F11);

        private void Awake()
        {
            Instance = this;
            Log = Logger;
            string dir = Path.GetDirectoryName(Info.Location);
            cfgTranslationFile = Config.Bind("General", "TranslationFile", "translation_ja.json",
                "翻訳ファイル（プラグインフォルダからの相対パス）");
            cfgFontFile = Config.Bind("General", "FontFile", "BIZUDPGothic-Regular.ttf",
                "日本語フォントファイル（プラグインフォルダからの相対パス）。見つからない場合はWindowsにインストール済みの BIZ UDPGothic を使用");
            cfgReloadKey = Config.Bind("General", "ReloadKey", new KeyboardShortcut(KeyCode.F10),
                "翻訳ファイルを再読み込みするキー（翻訳作業用）");

            var cfgDebug = Config.Bind("Debug", "WriteDebugLog", false,
                "true にするとプラグインのログを SirWhoopassJP_debug.log に即時書き込みます（不具合調査用）");
            if (cfgDebug.Value)
            {
                var path = Path.Combine(dir, "SirWhoopassJP_debug.log");
                try { File.WriteAllText(path, ""); } catch { }
                BepInEx.Logging.Logger.Listeners.Add(new FlushLogListener(path, Log));
            }

            var harmony = new Harmony(GUID);
            harmony.PatchAll(typeof(Plugin).Assembly);
            WindowModeFix.Apply(harmony);
            JaLocale = Locale.CreateLocale(new LocaleIdentifier(LocaleCode));
            JaLocale.name = "Japanese (ja)";
            Keep(JaLocale);

            pluginDir = dir;
            // BepInEx のマネージャーオブジェクトはゲーム側に破棄されることがあるため、
            // 専用の常駐オブジェクトでコルーチンと毎フレーム処理を動かす
            var go = new GameObject("SirWhoopassJP_Runner");
            go.hideFlags = HideFlags.HideAndDontSave;
            UnityEngine.Object.DontDestroyOnLoad(go);
            runner = go.AddComponent<Runner>();
            runner.StartCoroutine(Init(dir));
            Log.LogInfo("プラグインを読み込みました。ローカライズの初期化を待っています");
        }

        private Runner runner;
        internal Runner RunnerObj { get { return runner; } }

        private string pluginDir;
        private bool tablesBuilt;

        private IEnumerator Init(string dir)
        {
            pluginDir = dir;
            // Awake はゲーム起動処理の途中（Addressables 初期化前）に呼ばれるため、
            // ここで InitializationOperation に触ると例外になる。数フレーム待ってから、取得できるまで再試行する。
            for (int i = 0; i < 3; i++) yield return null;
            AsyncOperationHandle<LocalizationSettings> init = default(AsyncOperationHandle<LocalizationSettings>);
            int tries = 0;
            while (true)
            {
                bool ok = false;
                try { init = LocalizationSettings.InitializationOperation; ok = init.IsValid(); }
                catch (Exception ex) { if (++tries % 10 == 1) Log.LogInfo("ローカライズ初期化待ち: " + ex.Message); }
                if (ok) break;
                yield return new WaitForSecondsRealtime(0.5f);
            }
            while (!init.IsDone) yield return null;
            Log.LogInfo("ローカライズの初期化を確認しました");

            jpFont = CreateJapaneseFont(Path.Combine(dir, cfgFontFile.Value));
            ApplyFallback();

            EnsureLocaleAdded();
            InstallProviders();
            BuildTables();
            EnsureJaTableRegistered();

            LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
            SceneManager.sceneLoaded += (s, m) => { ApplyFallback(); if (jaActive) ScheduleRefresh(); };
            OnLocaleChanged(LocalizationSettings.SelectedLocale);
            if (jaActive) ResendLocaleChanged();
            Log.LogInfo("日本語化プラグインの初期化が完了しました");
        }

        internal void InstallProviders()
        {
            try
            {
                var sdb = LocalizationSettings.StringDatabase;
                if (!(sdb.TableProvider is JaTableProvider)) sdb.TableProvider = new JaTableProvider(sdb.TableProvider);
                var adb = LocalizationSettings.AssetDatabase;
                if (!(adb.TableProvider is JaTableProvider)) adb.TableProvider = new JaTableProvider(adb.TableProvider);
            }
            catch (Exception ex) { Log.LogWarning("TableProvider: " + ex.Message); }
        }

        // 日本語テーブルを StringDatabase の読み込み済みテーブル一覧に直接登録する
        // （TableProvider が使われない場合の保険。登録が消えていたら再登録して true を返す）
        private static PropertyInfo tableOpsProp;
        private static MethodInfo registerCompletedMethod;
        private AsyncOperationHandle<StringTable> jaHandle;
        internal bool EnsureJaTableRegistered()
        {
            try
            {
                if (JaStringTable == null) BuildTables();
                if (JaStringTable == null) return false;
                var db = LocalizationSettings.StringDatabase;
                var t = typeof(LocalizedDatabase<StringTable, StringTableEntry>);
                const BindingFlags bf = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                if (tableOpsProp == null) tableOpsProp = t.GetProperty("TableOperations", bf);
                if (registerCompletedMethod == null) registerCompletedMethod = t.GetMethod("RegisterCompletedTableOperation", bf);
                var dict = tableOpsProp.GetValue(db, null) as Dictionary<ValueTuple<LocaleIdentifier, string>, AsyncOperationHandle<StringTable>>;
                if (dict == null) { Log.LogWarning("TableOperations を取得できません"); return false; }
                // 英語テーブルが登録されているキー（テーブル名と GUID 文字列の両方）すべてに日本語テーブルを登録する
                var keys = new List<string> { JaStringTable.TableCollectionName };
                foreach (var kv in dict)
                    if (kv.Key.Item1.Code == "en" && !keys.Contains(kv.Key.Item2)) keys.Add(kv.Key.Item2);
                bool changed = false;
                foreach (var name in keys)
                {
                    var key = new ValueTuple<LocaleIdentifier, string>(JaLocale.Identifier, name);
                    AsyncOperationHandle<StringTable> h;
                    if (dict.TryGetValue(key, out h) && h.IsValid() && h.IsDone && h.Result == JaStringTable) continue;
                    if (!jaHandle.IsValid() || jaHandle.Result != JaStringTable)
                    {
                        jaHandle = Addressables.ResourceManager.CreateCompletedOperation(JaStringTable, null);
                        Addressables.ResourceManager.Acquire(jaHandle); // 解放されないように参照を保持
                        if (registerCompletedMethod != null) registerCompletedMethod.Invoke(db, new object[] { jaHandle });
                    }
                    dict[key] = jaHandle;
                    changed = true;
                    Log.LogInfo("日本語テーブルを登録: " + name);
                }
                return changed;
            }
            catch (Exception ex) { Log.LogWarning("日本語テーブル登録: " + ex); return false; }
        }

        // 日本語テーブルを同期的に構築（英語テーブルの SharedData を共有）
        internal void BuildTables()
        {
            if (tablesBuilt && JaStringTable != null) return; // 破棄されていたら作り直す
            tablesBuilt = true;
            try
            {
                var en = LocalizationSettings.AvailableLocales.GetLocale(new LocaleIdentifier("en"));
                var enTable = LocalizationSettings.StringDatabase.GetTable(LocalizationSettings.StringDatabase.DefaultTable, en);
                if (enTable == null) { Log.LogError("英語の文字列テーブルを取得できませんでした"); return; }
                var t = ScriptableObject.CreateInstance<StringTable>();
                t.name = enTable.TableCollectionName + "_ja";
                t.SharedData = enTable.SharedData;
                t.LocaleIdentifier = JaLocale.Identifier;
                Keep(t);
                JaStringTable = t;
                LoadTranslations(Path.Combine(pluginDir, cfgTranslationFile.Value), enTable);

                try
                {
                    var enAsset = LocalizationSettings.AssetDatabase.GetTable(LocalizationSettings.AssetDatabase.DefaultTable, en);
                    if (enAsset != null)
                    {
                        var a = ScriptableObject.CreateInstance<AssetTable>();
                        a.SharedData = enAsset.SharedData;
                        a.LocaleIdentifier = JaLocale.Identifier;
                        Keep(a);
                        JaAssetTable = a;
                    }
                }
                catch (Exception ex) { Log.LogWarning("アセットテーブル: " + ex.Message); }
            }
            catch (Exception ex) { Log.LogError("日本語テーブル構築エラー: " + ex); tablesBuilt = false; }
        }

        // 実行時に作ったアセットは Resources.UnloadUnusedAssets（シーン切替時など）で破棄されるため保護する
        internal static void Keep(UnityEngine.Object o)
        {
            if (o == null) return;
            o.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            UnityEngine.Object.DontDestroyOnLoad(o);
        }

        private void ScheduleRefresh()
        {
            refreshAt = Time.unscaledTime + 0.2f;
            refreshRound = 0;
        }

        // 日本語テーブルの準備前に英語（フォールバック）で表示されたテキストを読み直させる
        // ゲーム独自の AtomicLocalizeStringEvent も LocalizeStringEvent の派生なのでここで対象になる
        private static MethodInfo clearOpMethod, forceUpdateMethod;
        private void RefreshAllLocalizedTexts()
        {
            const BindingFlags bf = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            if (clearOpMethod == null) clearOpMethod = typeof(LocalizedString).GetMethod("ClearLoadingOperation", bf, null, Type.EmptyTypes, null);
            if (forceUpdateMethod == null) forceUpdateMethod = typeof(LocalizedString).GetMethod("ForceUpdate", bf, null, Type.EmptyTypes, null);
            int n = 0;
            foreach (var ev in Resources.FindObjectsOfTypeAll<UnityEngine.Localization.Components.LocalizeStringEvent>())
            {
                if (ev == null || !ev.gameObject.scene.IsValid()) continue; // プレハブ等は対象外
                var sr = ev.StringReference;
                if (sr == null || sr.IsEmpty) continue;
                try
                {
                    if (clearOpMethod != null) clearOpMethod.Invoke(sr, null);
                    if (forceUpdateMethod != null) forceUpdateMethod.Invoke(sr, null);
                    else if (ev.isActiveAndEnabled) ev.RefreshString();
                    n++;
                }
                catch (Exception ex) { Log.LogDebug("RefreshString: " + ex.Message); }
            }
            Log.LogInfo("翻訳テキストを読み直しました: " + n + " 件");
        }

        private void ResendLocaleChanged()
        {
            try
            {
                var m = typeof(LocalizationSettings).GetMethod("SendLocaleChangedEvents", BindingFlags.Instance | BindingFlags.NonPublic);
                if (m != null) m.Invoke(LocalizationSettings.Instance, new object[] { LocalizationSettings.SelectedLocale });
            }
            catch (Exception ex) { Log.LogWarning(ex.Message); }
        }

        internal static void EnsureLocaleAdded()
        {
            if (JaLocale == null) return;
            var provider = LocalizationSettings.AvailableLocales;
            if (provider == null) return;
            foreach (var l in provider.Locales)
                if (l != null && l.Identifier.Code == LocaleCode) return;
            provider.AddLocale(JaLocale);
        }

        private void LoadTranslations(string path, StringTable enTable)
        {
            var map = new Dictionary<long, string>();
            if (File.Exists(path))
            {
                try
                {
                    foreach (var item in JArray.Parse(File.ReadAllText(path)))
                    {
                        string ja = (string)item["ja"];
                        if (string.IsNullOrEmpty(ja)) continue;
                        long id = item["id"] != null ? (long)item["id"] : 0;
                        if (id == 0 && item["key"] != null)
                        {
                            var e = enTable.SharedData.GetEntry((string)item["key"]);
                            if (e != null) id = e.Id;
                        }
                        if (id != 0) map[id] = ja;
                    }
                }
                catch (Exception ex) { Log.LogError("翻訳ファイルの読み込みに失敗: " + ex.Message); }
            }
            else Log.LogWarning("翻訳ファイルが見つかりません: " + path);

            int translated = 0;
            foreach (var kv in enTable)
            {
                var enEntry = kv.Value;
                string text;
                if (map.TryGetValue(enEntry.KeyId, out text)) translated++;
                else text = enEntry.Value; // 未訳は英語
                var entry = JaStringTable.GetEntry(enEntry.KeyId) ?? JaStringTable.AddEntry(enEntry.KeyId, text);
                entry.Value = text;
                entry.IsSmart = enEntry.IsSmart;
            }
            Log.LogInfo(string.Format("翻訳 {0}/{1} 件を読み込みました", translated, enTable.Count));
        }

        private TMP_FontAsset CreateJapaneseFont(string path)
        {
            try
            {
                Font font = File.Exists(path) ? new Font(path) : Font.CreateDynamicFontFromOSFont("BIZ UDPGothic", 32);
                var fa = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 4096, 4096,
                    AtlasPopulationMode.Dynamic, true);
                if (fa == null) { Log.LogError("日本語フォントアセットの作成に失敗しました"); return null; }
                fa.name = "BIZ UDPGothic SDF";
                Keep(font);
                jpUnityFont = font;
                Keep(fa);
                if (fa.material != null) Keep(fa.material);
                if (fa.atlasTextures != null) foreach (var tex in fa.atlasTextures) if (tex != null) Keep(tex);
                return fa;
            }
            catch (Exception ex) { Log.LogError("フォント読み込みエラー: " + ex); return null; }
        }

        private void OnLocaleChanged(Locale locale)
        {
            jaActive = locale != null && locale.Identifier.Code == LocaleCode;
            ApplyFallback();
            if (jaActive)
            {
                InstallProviders();
                EnsureJaTableRegistered();
                ScheduleRefresh();
                runner.StartCoroutine(LogSample());
            }
        }

        // 診断用（F11）: 表示中のテキストとフォントの状態をログに出す
        private void DumpTexts()
        {
            int n = 0;
            foreach (var t in Resources.FindObjectsOfTypeAll<TMP_Text>())
            {
                if (t == null || !t.isActiveAndEnabled) continue;
                if (++n > 40) break;
                if (string.IsNullOrEmpty(t.text)) { Log.LogInfo("[診断] (空) " + t.gameObject.name + " / " + (t.transform.parent == null ? "" : t.transform.parent.name)); continue; }
                var f = t.font;
                string fb = "";
                if (f != null && f.fallbackFontAssetTable != null)
                    foreach (var x in f.fallbackFontAssetTable) fb += (x == null ? "null" : x.name) + ",";
                char c = t.text[0];
                Log.LogInfo(string.Format("[診断] {0} | 「{1}」 | font={2} mat={3} | fallback=[{4}] | 先頭文字あり:{5} 日本語フォントにあり:{6} | 表示文字数={7} color={8} alpha={9}",
                    t.gameObject.name, t.text.Length > 20 ? t.text.Substring(0, 20) : t.text,
                    f == null ? "null" : f.name, t.fontSharedMaterial == null ? "null" : t.fontSharedMaterial.shader.name,
                    fb, f != null && f.HasCharacter(c), jpFont != null && jpFont.HasCharacter(c, true),
                    t.textInfo == null ? -1 : t.textInfo.characterCount, t.color, t.alpha));
            }
            int m = 0;
            foreach (var t in Resources.FindObjectsOfTypeAll<UnityEngine.UI.Text>())
            {
                if (t == null || !t.isActiveAndEnabled) continue;
                if (++m > 30) break;
                Log.LogInfo(string.Format("[診断] UI.Text {0} | 「{1}」 | font={2} dynamic={3}", t.gameObject.name,
                    t.text == null ? "null" : (t.text.Length > 20 ? t.text.Substring(0, 20) : t.text),
                    t.font == null ? "null" : t.font.name, t.font != null && t.font.dynamic));
            }
            Log.LogInfo("[診断] TMP_Text 件数 " + n + " / TMP_Settings.fallback " + (TMP_Settings.fallbackFontAssets == null ? -1 : TMP_Settings.fallbackFontAssets.Count)
                + " / jpFont atlas " + (jpFont == null || jpFont.atlasTexture == null ? "null" : jpFont.atlasTexture.width + "x" + jpFont.atlasTexture.height));
        }

        // 動作確認用: 日本語選択時に実際に返る文字列をログに出す
        private IEnumerator LogSample()
        {
            var op = LocalizationSettings.StringDatabase.GetLocalizedStringAsync("mainmenu.main.settings");
            while (!op.IsDone) yield return null;
            var tbl = LocalizationSettings.StringDatabase.GetTable(LocalizationSettings.StringDatabase.DefaultTable);
            Log.LogInfo(string.Format("動作確認: 'Settings' → 「{0}」 / テーブル {1} ({2}件) / 既定テーブル名 {3}",
                op.Result, tbl == null ? "null" : tbl.name, tbl == null ? 0 : tbl.Count,
                LocalizationSettings.StringDatabase.DefaultTable.TableCollectionName));

        }

        // 日本語選択時はフォールバックの先頭（中国語フォント等より優先）、それ以外は末尾に置く
        private void PlaceJpFont(List<TMP_FontAsset> list)
        {
            int idx = list.IndexOf(jpFont);
            if (jaActive)
            {
                if (idx == 0) return;
                if (idx > 0) list.RemoveAt(idx);
                list.Insert(0, jpFont);
            }
            else
            {
                if (idx >= 0 && idx == list.Count - 1) return;
                if (idx >= 0) list.RemoveAt(idx);
                list.Add(jpFont);
            }
        }

        private void ApplyFallback()
        {
            if (jpFont == null) return;
            foreach (var fa in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
            {
                if (fa == null || fa == jpFont) continue;
                var list = fa.fallbackFontAssetTable;
                if (list == null) { list = new List<TMP_FontAsset>(); fa.fallbackFontAssetTable = list; }
                PlaceJpFont(list);
            }
            try
            {
                var g = TMP_Settings.fallbackFontAssets;
                if (g != null) PlaceJpFont(g);
            }
            catch { }
            ApplyLegacyFonts();
        }

        // 旧 UI.Text: 日本語選択中は日本語フォントに差し替え、それ以外では元のフォントに戻す
        private void ApplyLegacyFonts()
        {
            if (jpUnityFont == null) return;
            foreach (var t in Resources.FindObjectsOfTypeAll<UnityEngine.UI.Text>())
            {
                if (t == null || !t.gameObject.scene.IsValid()) continue; // プレハブ等のアセットは対象外
                if (jaActive)
                {
                    if (t.font != jpUnityFont) { origFonts[t] = t.font; t.font = jpUnityFont; }
                }
                else
                {
                    Font o;
                    if (t.font == jpUnityFont && origFonts.TryGetValue(t, out o) && o != null) t.font = o;
                }
            }
            if (!jaActive) origFonts.Clear();
        }

        private bool tickLogged;
        internal void Tick()
        {
            if (!tickLogged) { tickLogged = true; Log.LogInfo("毎フレーム処理を開始しました"); }
            // 後から読み込まれたフォントにも適用
            // ロケール切替時にゲーム側がテーブル一覧をリセットすることがあるので、消えていたら再登録して表示を更新
            if (jaActive && Time.unscaledTime >= nextTableCheck)
            {
                nextTableCheck = Time.unscaledTime + 0.25f;
                if (EnsureJaTableRegistered()) ScheduleRefresh();
            }
            if (refreshAt > 0f && Time.unscaledTime >= refreshAt)
            {
                refreshAt = 0f;
                RefreshAllLocalizedTexts();
                if (++refreshRound < 2) refreshAt = Time.unscaledTime + 2f; // 後から作られるUIのため2秒後にもう一度
            }
            if (jpFont != null && Time.unscaledTime >= nextFontScan)
            {
                nextFontScan = Time.unscaledTime + 1f;
                ApplyFallback();
            }
            if (dumpKey.IsDown()) DumpTexts();
            if (JaStringTable != null && cfgReloadKey.Value.IsDown())
            {
                var en = LocalizationSettings.AvailableLocales.GetLocale(new LocaleIdentifier("en"));
                var enTable = LocalizationSettings.StringDatabase.GetTable(LocalizationSettings.StringDatabase.DefaultTable, en);
                LoadTranslations(Path.Combine(pluginDir, cfgTranslationFile.Value), enTable);
                if (jaActive) ResendLocaleChanged();
            }
        }
    }

    // ゲーム側の不具合対策: ウィンドウモード変更直後は Screen.fullScreenMode がまだ古い値のため、
    // ドロップダウンに直前のモード名が表示されてしまう。数フレーム後に選択したモード名で表示し直す。
    internal static class WindowModeFix
    {
        private static FieldInfo dropdownField;
        private static MethodInfo changeInfo;

        internal static void Apply(Harmony harmony)
        {
            try
            {
                var t = AccessTools.TypeByName("AtomicExtensions.AtomicGameSettingsManager");
                var setter = t == null ? null : AccessTools.PropertySetter(t, "WindowMode");
                if (setter == null) { Plugin.Log.LogWarning("WindowMode が見つからないため表示修正をスキップ"); return; }
                dropdownField = AccessTools.Field(t, "dropdownFullScreenMode");
                harmony.Patch(setter, postfix: new HarmonyMethod(typeof(WindowModeFix), "Postfix"));
            }
            catch (Exception ex) { Plugin.Log.LogWarning("WindowModeFix: " + ex.Message); }
        }

        private static void Postfix(object __instance, FullScreenMode value)
        {
            if (!ReferenceEquals(Plugin.Instance, null) && !ReferenceEquals(Plugin.Instance.RunnerObj, null))
                Plugin.Instance.RunnerObj.StartCoroutine(Refresh(__instance, value.ToString()));
        }

        private static IEnumerator Refresh(object mgr, string id)
        {
            for (int i = 0; i < 3; i++) yield return null;
            try
            {
                var dd = dropdownField == null ? null : dropdownField.GetValue(mgr);
                if (dd == null) yield break;
                if (changeInfo == null) changeInfo = AccessTools.Method(dd.GetType(), "ChangeDropdownInfo", new[] { typeof(string) });
                if (changeInfo != null) changeInfo.Invoke(dd, new object[] { id });
            }
            catch (Exception ex) { Plugin.Log.LogDebug("WindowModeFix.Refresh: " + ex.Message); }
        }
    }

    internal class FlushLogListener : ILogListener
    {
        private readonly string path;
        private readonly ILogSource source;
        public FlushLogListener(string path, ILogSource source) { this.path = path; this.source = source; }
        public void LogEvent(object sender, LogEventArgs e)
        {
            if (e.Source != source) return;
            try { File.AppendAllText(path, DateTime.Now.ToString("HH:mm:ss.fff") + " " + e.Level + " " + e.Data + Environment.NewLine); } catch { }
        }
        public void Dispose() { }
    }

    internal class Runner : MonoBehaviour
    {
        private void Update()
        {
            if (!ReferenceEquals(Plugin.Instance, null)) Plugin.Instance.Tick();
        }
    }

    internal class JaTableProvider : ITableProvider
    {
        private readonly ITableProvider inner;
        public JaTableProvider(ITableProvider inner) { this.inner = inner; }

        public AsyncOperationHandle<TTable> ProvideTableAsync<TTable>(string tableCollectionName, Locale locale) where TTable : LocalizationTable
        {
            if (locale != null && locale.Identifier.Code == Plugin.LocaleCode && !ReferenceEquals(Plugin.Instance, null))
            {
                Plugin.Log.LogInfo("TableProvider に日本語テーブルを要求されました: " + tableCollectionName + " (" + typeof(TTable).Name + ")");
                Plugin.Instance.BuildTables();
                LocalizationTable table = null;
                if (typeof(TTable) == typeof(StringTable)) table = Plugin.JaStringTable;
                else if (typeof(TTable) == typeof(AssetTable)) table = Plugin.JaAssetTable;
                if (table != null)
                    return Addressables.ResourceManager.CreateCompletedOperation((TTable)table, null);
            }
            return inner != null ? inner.ProvideTableAsync<TTable>(tableCollectionName, locale) : default(AsyncOperationHandle<TTable>);
        }
    }

    // ロケール一覧が参照されるたびに ja が含まれていることを保証（設定画面のドロップダウン・保存済み設定の復元用）
    [HarmonyPatch(typeof(LocalesProvider), "get_Locales")]
    internal static class LocalesProviderPatch
    {
        private static bool busy;
        private static void Postfix(LocalesProvider __instance, List<Locale> __result)
        {
            if (busy || Plugin.JaLocale == null || __result == null) return;
            if (!__instance.PreloadOperation.IsDone) return;
            foreach (var l in __result) if (l != null && l.Identifier.Code == Plugin.LocaleCode) return;
            busy = true;
            try { __instance.AddLocale(Plugin.JaLocale); } finally { busy = false; }
        }
    }
}
