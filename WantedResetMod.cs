// SPDX-License-Identifier: MIT
// Copyright (c) 2026 lzxinfp-iiii
using System;
using System.Collections.Generic;
using System.IO;
using QFSW.QC;
using TMPro;
using UnityEngine;

namespace WantedReset
{
    /// <summary>
    /// 深空当铺（Probably Stolen）通缉人物状态重置 Mod。
    /// 按人物单独重置：把该角色的全部剧情进度、特殊日期、排期、事件队列、电话状态等
    /// 清回初始状态（已获得的赏金、派系/安保声望不回退）。
    /// 触发方式：热键（默认 F7）开关面板、控制台命令 wanted-reset &lt;角色&gt;、F9 调试按钮。
    /// 面板为三列表格，mod 自建到访追踪以区分"未出现 / 来过但未遇见 / 未举报"等状态。
    /// 开发说明见 AGENTS.md。
    /// </summary>
    public class WantedResetMod : IMod
    {
        public const string MOD_ID = "wanted_reset";
        public const string HOTKEY_BINDING_ID = "wanted_reset_hotkey";
        public const string WINDOW_ID = "wanted_reset_menu";
        public const string REPO_URL = "https://github.com/lzxinfp-iiii/Probably-Stolen-Wanted-Reset";
        public const string MOD_VERSION = "1.1";
        public const string CONFIRM_WINDOW_ID = "wanted_reset_confirm";
        public const string BACKUP_TOAST_ID = "wanted_reset_backup_toast";

        private static WantedResetMod instance;

        private ModLog log;
        private GameObject hostObject;
        private WantedResetBehavior behavior;

        /// <summary>一个可重置角色的完整定义。</summary>
        public sealed class Character
        {
            public string Id;                                  // 命令/参数 id
            public string DisplayName;                         // 显示名
            public string PosterId;                            // wantedStatus 海报键（无则 null）
            public string PoolId;                              // possibleRandomWantedClient 候选池条目（无则 null）
            public string[] ClientIds;                         // 该角色的全部客户标识符（用于清理 tracker/队列/arrestedClients）
            public string[] EventIds;                          // 需要撤销排队的 StoreEvent 标识符
            public Action<StoreClientData> ResetFields;        // 存档字段复位
            public Action Extra;                               // 额外动作：电话、静态标志、重新锚定剧情等
        }

        private static readonly Character[] Characters =
        {
            new Character
            {
                Id = "wanted1",
                DisplayName = "詹姆斯·贝利 James Bailey（wanted1）",
                PosterId = "wanted1",
                PoolId = "wanted1",
                ClientIds = new[] { "wanted1", "wanted1_return" },
                EventIds = new string[0],
                ResetFields = data => { data.jamesBaileyMetDay = -1; }
            },
            new Character
            {
                Id = "wanted2",
                DisplayName = "屠夫 The Butcher（wanted2）",
                PosterId = "wanted2",
                PoolId = "wanted2",
                ClientIds = new[] { "wanted2", "wanted2_return", "sawyerButcherOffer" },
                EventIds = new string[0],
                ResetFields = data =>
                {
                    data.butcherMetDay = -1;
                    data.butcherArrestedDay = -1;
                    data.isButcherReportWarningDone = false;
                    data.isButcherVandalismDone = false;
                    data.butcherVandalismMorningDay = -1;
                    data.isButcherCleaverLeft = false;
                    data.butcherCleaverDay = -1;
                    data.isSawyerButcherOfferDone = false;
                    data.isButcherHuntOver = false;
                }
            },
            new Character
            {
                Id = "wanted3",
                DisplayName = "亚瑟·拉弗勒 Arthur Lafleur（wanted3）",
                PosterId = "wanted3",
                PoolId = "wanted3",
                ClientIds = new[] { "wanted3" },
                EventIds = new[] { "Wanted3CapturedEvent" },
                ResetFields = null
            },
            new Character
            {
                Id = "wanted4",
                DisplayName = "奥丁 Odin（wanted4）",
                PosterId = "wanted4",
                PoolId = null,
                ClientIds = new[] { "wanted4", "wanted4Normal" },
                EventIds = new string[0],
                ResetFields = null,
                Extra = () =>
                {
                    PlayerStore store = PlayerStore.Instance;
                    store.odinBudget = 350;
                    if (store.PhoneClientDict != null
                        && store.PhoneClientDict.TryGetValue(StorePhoneClient.REV_MERCHANT_NUMBER, out StorePhoneClient rev))
                    {
                        rev.phoneState = StorePhoneClient.PhoneState.NotResponding;
                        rev.dialedBefore = false;
                        rev.amountSpent = 0;
                    }
                    // 奥丁的首次上门是固定天数（第 2 / 10 天），重置后排到明天重演开场。
                    store.QueueFuturClient("wanted4", 1);
                }
            },
            new Character
            {
                Id = "wanted5",
                DisplayName = "卢 Lou（wanted5）",
                PosterId = "wanted5",
                PoolId = null,
                ClientIds = new[] { "wanted5", "wanted5morning", "louBombVisit", "louBoxDrop", "louBoxCollect", "louDisguise", "louDemandCollect" },
                EventIds = new[] { "louAdmiralAssassinated", "louWarehouseShootout" },
                ResetFields = data =>
                {
                    data.louEligibleDay = -1;
                    data.louFirstVisitDay = -1;
                    data.louMetDay = -1;
                    data.louArrestedDay = -1;
                    data.louShotDay = -1;
                    data.louOperativeMetDay = -1;
                    data.louOperativeSprite = "";
                    data.isLouTransmitterGiven = false;
                    data.isLouAmmoLeft = false;
                    data.louLockerDay = -1;
                    data.isLouLockerShort = false;
                    data.louLockerPaidDay = -1;
                    data.louCapturedDay = -1;
                    data.isLouOperativeRewardGiven = false;
                    data.isLouOperativeSuspicionApplied = false;
                    data.isLouOperativeQuestioned = false;
                    data.louRevealDay = -1;
                    data.louTrapDay = -1;
                    data.isLouTrapWon = false;
                    data.isLouThankYouGiven = false;
                    data.isLouLockerReissued = false;
                    data.louMorningDay = -1;
                    if (data.louBoughtItemIds != null) data.louBoughtItemIds.Clear();
                    data.louBombVisitDay = -1;
                    data.louBoxDropDay = -1;
                    data.louBoxCollectDay = -1;
                    data.isLouBoxNotPlaced = false;
                    data.isLouBombPlaced = false;
                    data.isLouBombVisitPending = false;
                    data.louDisguiseDay = -1;
                    data.louDemandGiven = 0;
                    data.louDemandDay = -1;
                },
                Extra = () =>
                {
                    try
                    {
                        ModReflect.SetStatic(typeof(LouOperativeHelper), "isRevealScheduled", false);
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning("[通缉人物状态重置] 复位卢的静态标志失败（不影响其余重置）：" + ex.Message);
                    }
                }
            },
            new Character
            {
                Id = "wanted6",
                DisplayName = "李北文 Li Beiwen（wanted6）",
                PosterId = "wanted6",
                PoolId = "wanted6",
                ClientIds = new[] { "wanted6", "wanted6_supply", "wanted6_finale" },
                EventIds = new string[0],
                ResetFields = data =>
                {
                    data.liNextVisit = 0;
                    data.liNextVisitDay = -1;
                }
            },
            new Character
            {
                Id = "wanted7",
                DisplayName = "胡安 Juan（wanted7）",
                PosterId = "wanted7",
                PoolId = "wanted7",
                ClientIds = new[] { "wanted7" },
                EventIds = new string[0],
                ResetFields = data =>
                {
                    data.isJuanMet = false;
                    data.isJuanReportPleaDone = false;
                }
            },
            new Character
            {
                Id = "wanted8",
                DisplayName = "约翰·史密斯 John Smith（wanted8）",
                PosterId = "wanted8",
                PoolId = "wanted8",
                ClientIds = new[] { "wanted8", "wanted8_weekly", "wanted8_return", "wanted8_vandal" },
                EventIds = new string[0],
                ResetFields = data =>
                {
                    data.johnSmithMetDay = -1;
                    data.johnSmithReportedDay = -1;
                    data.johnSmithReturnReportedDay = -1;
                    data.isJohnSmithReturnQueued = false;
                    data.isJohnSmithVandalismDone = false;
                    data.isJohnSmithVandalVisitPending = false;
                }
            },
            new Character
            {
                Id = "wanted9",
                DisplayName = "勒鲁瓦 Leroy（wanted9）",
                PosterId = "wanted9",
                PoolId = "wanted9",
                ClientIds = new[] { "wanted9" },
                EventIds = new string[0],
                ResetFields = null
            },
            new Character
            {
                Id = "serpico",
                DisplayName = "塞尔皮科 Serpico",
                PosterId = null, // 海报由 SerpicoStoryline.ResetProgress() 处理
                PoolId = null,
                ClientIds = new[] { "serpico1", "serpico3", "serpico4", "serpico5", "serpico6", "serpico7", "serpicoOfficerReturn", "serpicoConclusion", "georgioSerpicoLetter" },
                EventIds = new string[0],
                ResetFields = data => { data.serpicoTestStartDay = -1; },
                Extra = () =>
                {
                    SerpicoStoryline.ResetProgress();
                    StorylineSchedule.DebugReanchor("serpico", StoreStation.Instance.dayCounter);
                }
            },
            new Character
            {
                Id = "eleanor",
                DisplayName = "埃莉诺 Eleanor",
                PosterId = null,
                PoolId = null,
                ClientIds = new[] { "eleanorIntro", "eleanor2", "eleanor3", "eleanor4", "eleanor5", "eleanor6", "eleanorScav", "eleanor7", "eleanor8", "eleanor9", "eleanorThreat", "eleanorUncle", "eleanorWarned", "eleanorBailOfficer", "eleanorFreed" },
                EventIds = new[] { "eleanorLeak" },
                ResetFields = data =>
                {
                    data.eleanorFund = 500;
                    data.eleanorHelpedTimes = 0;
                    data.eleanorArrested = false;
                    data.eleanorArrestDay = -1;
                    data.eleanorArrestVisit = 0;
                    data.eleanorBailChoice = 0;
                    data.eleanorBailDay = -1;
                    data.eleanorFreedVisitDay = -1;
                    data.eleanorUncleReported = false;
                    data.eleanorWarnedDay = -1;
                    data.eleanorSavings = 0;
                    data.eleanorPlanDay = -1;
                    data.eleanorScavLastDay = -1;
                    data.eleanorSavingsDoneDay = -1;
                    data.eleanorDriveVisitDay = -1;
                    data.eleanorThreatVisitDay = -1;
                    data.eleanorDriveChoice = 0;
                    data.eleanorChoiceDay = -1;
                    data.eleanorConclusionDay = -1;
                    data.nutrifruitSeedsFreed = false;
                    data.isEleanorDead = false;
                },
                Extra = () =>
                {
                    StorylineSchedule.DebugReanchor("eleanor", StoreStation.Instance.dayCounter);
                }
            },
            new Character
            {
                Id = "lun",
                DisplayName = "伦警官 Officer Lun",
                PosterId = null,
                PoolId = null,
                ClientIds = new[] { "officerLunVisit", "officerLunShot", "lunCriminel", "officerLunBackOnDuty", "officerLunSurplus", "officerLunInspection" },
                EventIds = new string[0],
                ResetFields = data =>
                {
                    data.lunAddictionLevel = 0;
                    data.officerLunArrested = false;
                },
                Extra = () =>
                {
                    StorylineSchedule.DebugReanchor("lun", StoreStation.Instance.dayCounter);
                }
            },
            new Character
            {
                Id = "blackmailer",
                DisplayName = "敲诈者 Blackmailer",
                PosterId = null,
                PoolId = null,
                ClientIds = new[] { "blackmailer_intro", "blackmailer" },
                EventIds = new string[0],
                ResetFields = data =>
                {
                    // 敲诈线由"敲诈"特性驱动：解决后特性被移除。若追踪到曾涉及该线，恢复特性让其回归。
                    PlayerStore store = PlayerStore.Instance;
                    bool wasInvolved = ModHelper.GetModDataInt(MOD_ID, TrackKey("blackmailer", "met"), -1) >= 0
                        || ModHelper.GetModDataInt(MOD_ID, TrackKey("blackmailer", "queued"), -1) >= 0;
                    if (wasInvolved && !StartingPerk.IsBlackmail() && store.startingPerks != null)
                    {
                        store.startingPerks.Add(StartingPerkList.Blackmail());
                    }
                },
                Extra = null
            },
            new Character
            {
                Id = "aug",
                DisplayName = "改造人 Aug",
                PosterId = null,
                PoolId = null,
                ClientIds = new string[0],
                EventIds = new string[0],
                ResetFields = null,
                Extra = () =>
                {
                    // 改造人线由霰弹枪解锁事件武装；重置后直接重新武装（augPresence=15），
                    // 改造人客户将按原节奏（约每 6–8 天）继续随机上门。
                    PlayerStore store = PlayerStore.Instance;
                    store.isAugIntroduced = true;
                    store.augPresence = 15;
                    store.isAugEnded = false;
                    store.nextAugSpawnDay = -1;
                }
            },
            new Character
            {
                Id = "georgio",
                DisplayName = "乔治奥 Georgio",
                PosterId = null,
                PoolId = null,
                ClientIds = new[] { "georgio1", "georgio1_1", "georgio_backpack", "georgio_assistance", "georgio2", "georgio3", "georgio4", "georgio_luck_intro", "georgio_luck_sale", "georgio_nuclear_waste", "georgioLoan", "georgioLoanPayback" },
                EventIds = new string[0],
                ResetFields = data =>
                {
                    data.georgioNuclearWasteVisited = false;
                    data.nuclearWasteDumped = 0;
                    data.nuclearWasteLeftOnCounter = 0;
                    PlayerStore store = PlayerStore.Instance;
                    store.loanOfferedToGeorgio = 0;
                    store.dayWhenLoanOfferedGeorgio = 0;
                },
                Extra = () =>
                {
                    StorylineSchedule.DebugReanchor("georgio", StoreStation.Instance.dayCounter);
                }
            }
        };

        /// <summary>每个人物重置后的到来逻辑（面板第二页展示）。</summary>
        private static readonly Dictionary<string, string> ArrivalNotes = new Dictionary<string, string>
        {
            { "wanted1", "回到随机通缉池；首次见面后每 14 天返场（未被举报时）。" },
            { "wanted2", "回到随机通缉池；首次见面后每 7 天返场（未被举报时）。" },
            { "wanted3", "回到随机通缉池；按随机节奏上门。" },
            { "wanted4", "重置后自动排到次日上门，重演开场（原版开场固定第 2/10 天）。" },
            { "wanted5", "持有营业许可时自动重新安排首访（缺钱或最多 14 天内），随后按链式排期推进：被捕 +3 天早访、炸弹 +4、递盒 +4、取盒 +1、伪装 +4、收账 +7……" },
            { "wanted6", "回到随机通缉池；离开后 3 天补给上门，按供货进度约终局。" },
            { "wanted7", "回到随机通缉池；认识后每 8 天到访一次（未被举报时）。" },
            { "wanted8", "回到随机通缉池；首次见面后每 7 天到访；若被举报，3 天后有回报访问。" },
            { "wanted9", "回到随机通缉池；按随机节奏上门。" },
            { "serpico", "剧情起点重新锚定到数日后（与其他剧情至少间隔 4 天），从第一幕按原节奏逐天上演。" },
            { "eleanor", "剧情起点重新锚定到数日后，从第一幕按原节奏逐天上演。" },
            { "lun", "剧情起点重新锚定到数日后，从第一幕按原节奏逐天上演。" },
            { "blackmailer", "恢复「敲诈」特性后，他会在每逢 day%7==1 的日子（每 7 天）上门；付钱/举报等方式解决后特性被移除。" },
            { "aug", "重置后立即重新武装：威胁值回到 15。\n· 改造人客户约每 6–8 天上门一次，到店后自行识别并处理。\n· 举报或击毙一个：威胁值下降（Cozy/Normal −25，Hard −10，Challenge −8）。\n· 放走一个：威胁值上升（Cozy/Normal +10，Hard +15，Challenge +16）。\n· 威胁值清零，且距引入满 50 天后，安保上门结案。\n· 威胁值满 100，且在 Hard/Challenge 难度（或选了「改造人死敌」特性）时，当晚结算直接触发改造人结局、游戏结束；Cozy/Normal 不会因此结束。" },
            { "georgio", "剧情起点重新锚定到数日后（与其他剧情至少间隔 4 天），从第一幕按原节奏逐天上演；贷款与核废料等标记清回初始。" }
        };

        /// <summary>到来逻辑英文说明（说明页切换语言时使用）。</summary>
        private static readonly Dictionary<string, string> ArrivalNotesEn = new Dictionary<string, string>
        {
            { "wanted1", "Back in the random spawn pool; returns every 14 days after the first meeting (while unreported)." },
            { "wanted2", "Back in the random spawn pool; returns every 7 days after the first meeting (while unreported)." },
            { "wanted3", "Back in the random spawn pool; arrives on the standard random schedule." },
            { "wanted4", "After reset, his intro is re-queued for tomorrow (vanilla intro is hard-coded to day 2/10)." },
            { "wanted5", "With a business permit, Lou's first visit is re-scheduled automatically (within 14 days, sooner when cash is low), then the chain continues: arrest +3d, bomb +4d, box drop +4d, collect +1d, disguise +4d, demand +7d…" },
            { "wanted6", "Back in the random spawn pool; supply visit 3 days after leaving, finale scheduled by supply progress." },
            { "wanted7", "Back in the random spawn pool; visits every 8 days once met (while unreported)." },
            { "wanted8", "Back in the random spawn pool; weekly visits after the first meeting; a return visit 3 days after being reported." },
            { "wanted9", "Back in the random spawn pool; arrives on the standard random schedule." },
            { "serpico", "Storyline start re-anchored a few days out (kept ≥4 days from other storylines) and replays from the first act." },
            { "eleanor", "Storyline start re-anchored a few days out and replays from the first act." },
            { "lun", "Storyline start re-anchored a few days out and replays from the first act." },
            { "blackmailer", "Re-arms the 'Blackmail' perk; he then visits on days where day % 7 == 1 (weekly) until resolved (paying, refusing or reporting removes the perk)." },
            { "aug", "Re-arms immediately: threat returns to 15.\n· Aug customers arrive roughly every 6-8 days; identify and deal with them at the counter.\n· Report or shoot one: threat drops (Cozy/Normal -25, Hard -10, Challenge -8).\n· Let one leave: threat rises (Cozy/Normal +10, Hard +15, Challenge +16).\n· At 0 threat, 50 days after the intro, security closes the case.\n· At 100 threat on Hard/Challenge (or with the \"Aug Menace\" perk), the run ends that night with the Aug ending; Cozy/Normal never end this way." },
            { "georgio", "Storyline start re-anchored a few days out (kept ≥4 days from other storylines) and replays from the first act; loan and nuclear-waste flags are reset." }
        };

        /// <summary>人物中文名/英文名（面板第二列切换显示）。</summary>
        private static readonly Dictionary<string, string> NameZh = new Dictionary<string, string>
        {
            { "wanted1", "詹姆斯·贝利" }, { "wanted2", "屠夫" }, { "wanted3", "亚瑟·拉弗勒" },
            { "wanted4", "奥丁" }, { "wanted5", "卢" }, { "wanted6", "李北文" },
            { "wanted7", "胡安" }, { "wanted8", "约翰·史密斯" }, { "wanted9", "勒鲁瓦" },
            { "serpico", "塞尔皮科" }, { "eleanor", "埃莉诺" }, { "lun", "伦警官" },
            { "blackmailer", "敲诈者" }, { "aug", "改造人" }, { "georgio", "乔治奥" }
        };

        private static readonly Dictionary<string, string> NameEn = new Dictionary<string, string>
        {
            { "wanted1", "James Bailey" }, { "wanted2", "The Butcher" }, { "wanted3", "Arthur Lafleur" },
            { "wanted4", "Odin" }, { "wanted5", "Lou" }, { "wanted6", "Li Beiwen" },
            { "wanted7", "Juan" }, { "wanted8", "John Smith" }, { "wanted9", "Leroy" },
            { "serpico", "Serpico" }, { "eleanor", "Eleanor" }, { "lun", "Officer Lun" },
            { "blackmailer", "Blackmailer" }, { "aug", "Aug" }, { "georgio", "Georgio" }
        };

        private static bool useEnglishNames;

        /// <summary>当前打开的面板窗口（用于 F7 开关窗判断）。</summary>
        private CustomUIWindow panelWindow;

        /// <summary>是否处于"等待按下新热键"的捕获状态。</summary>
        private bool capturingHotkey;

        /// <summary>该存档在安装本 mod 之前就已存在（旧档历史无法补记）。</summary>
        private static bool runPredatesMod;

        private static string GetName(Character character)
        {
            string name;
            if (useEnglishNames && NameEn.TryGetValue(character.Id, out name))
            {
                return name;
            }
            if (NameZh.TryGetValue(character.Id, out name))
            {
                return name;
            }
            return character.DisplayName;
        }

        /// <summary>界面文案：按当前语言取中文或英文。</summary>
        private static string T(string zh, string en)
        {
            return useEnglishNames ? en : zh;
        }

        public void Init(ModManifest manifest)
        {
            instance = this;
            log = new ModLog(manifest);
        }

        public void OnEnable()
        {
            // 注册自定义热键（默认 F7），会出现在 游戏设置→按键 里，可自由改键。
            KeyBindHelper.Bindings.RemoveAll(binding => binding.id == HOTKEY_BINDING_ID);
            KeyBindHelper.Bindings.Add(new KeyBindHelper.Binding
            {
                id = HOTKEY_BINDING_ID,
                defaultKey = KeyCode.F7,
                label = () => "打开/关闭通缉人物状态重置面板"
            });

            ModHelper.AddDebugFunction(MOD_ID, ModHelper.DEBUG_CATEGORY_COMMAND, "打开通缉人物状态重置面板", OpenPanel);
            ModHelper.AddDebugFunction(MOD_ID, ModHelper.DEBUG_CATEGORY_COMMAND, "重置全部通缉角色剧情", ResetAll, tall: true);

            ModHook.OnShutterOpenedLate += OnShutterOpenedLate;
            ModHook.OnGameLoadedNormal += OnGameLoadedNormal;
            ModHook.OnNewGameStarted += OnNewGameStarted;

            hostObject = new GameObject("WantedResetHost");
            UnityEngine.Object.DontDestroyOnLoad(hostObject);
            behavior = hostObject.AddComponent<WantedResetBehavior>();
            behavior.Init(this);

            log.Log("已加载：F7 打开/关闭面板（设置→按键 或面板右下角可改键），或使用控制台命令 wanted-reset <角色>。");
        }

        public void OnDisable()
        {
            ModHook.OnShutterOpenedLate -= OnShutterOpenedLate;
            ModHook.OnGameLoadedNormal -= OnGameLoadedNormal;
            ModHook.OnNewGameStarted -= OnNewGameStarted;
            ModHelper.RemoveDebugFunctions(MOD_ID);
            if (behavior != null)
            {
                UnityEngine.Object.Destroy(behavior);
                behavior = null;
            }
            if (hostObject != null)
            {
                UnityEngine.Object.Destroy(hostObject);
                hostObject = null;
            }
            instance = null;
        }

        /// <summary>打开重置面板（默认"重置"页）。</summary>
        /// <summary>新档开始：从今天起追踪记录可信。</summary>
        private void OnNewGameStarted(string scenarioId)
        {
            ModHelper.SetModDataBool(MOD_ID, "tracking_seeded", true);
            runPredatesMod = false;
        }

        /// <summary>读档：若该档在本 mod 安装前就存在，标记为"旧档历史未知"。</summary>
        private void OnGameLoadedNormal()
        {
            runPredatesMod = !ModHelper.GetModDataBool(MOD_ID, "tracking_seeded", false);
            ModHelper.SetModDataBool(MOD_ID, "tracking_seeded", true);
        }

        /// <summary>开门流程结束：扫描当天客户队列，记录追踪人物的"排过队"。</summary>
        private void OnShutterOpenedLate()
        {
            PlayerStore store = PlayerStore.Instance;
            if (store == null || store.storeClientManager == null || store.storeClientManager.clientStack == null)
            {
                return;
            }
            foreach (StoreClient client in store.storeClientManager.clientStack)
            {
                if (client == null)
                {
                    continue;
                }
                Character character = FindCharacter(client.identifier);
                if (character != null)
                {
                    MarkQueued(character.Id);
                }
            }
        }

        // ---------- 到访追踪（mod 自建，随存档持久化） ----------

        private static string TrackKey(string characterId, string kind)
        {
            return "track:" + characterId + ":" + kind;
        }

        internal static void MarkQueued(string characterId)
        {
            if (ModHelper.GetModDataInt(MOD_ID, TrackKey(characterId, "queued"), -1) < 0)
            {
                ModHelper.SetModDataInt(MOD_ID, TrackKey(characterId, "queued"), 1);
            }
        }

        internal static void MarkMet(string characterId)
        {
            if (ModHelper.GetModDataInt(MOD_ID, TrackKey(characterId, "met"), -1) < 0)
            {
                ModHelper.SetModDataInt(MOD_ID, TrackKey(characterId, "met"), 1);
            }
        }

        private static bool IsQueued(string characterId)
        {
            return ModHelper.GetModDataInt(MOD_ID, TrackKey(characterId, "queued"), -1) >= 0;
        }

        private static void ClearTracking(Character character)
        {
            ModHelper.RemoveModData(MOD_ID, TrackKey(character.Id, "queued"));
            ModHelper.RemoveModData(MOD_ID, TrackKey(character.Id, "met"));
        }

        /// <summary>是否遇见过：mod 追踪优先，其次用原版存档字段补记（旧档兼容）。</summary>
        private bool IsMet(Character character)
        {
            if (ModHelper.GetModDataInt(MOD_ID, TrackKey(character.Id, "met"), -1) >= 0)
            {
                return true;
            }
            StoreClientData data = (PlayerStore.Instance != null) ? PlayerStore.Instance.storeClientData : null;
            bool seeded = false;
            if (data != null)
            {
                switch (character.Id)
                {
                    case "wanted1": seeded = data.jamesBaileyMetDay >= 0; break;
                    case "wanted2": seeded = data.butcherMetDay >= 0; break;
                    case "wanted5": seeded = data.louMetDay >= 0; break;
                    case "wanted7": seeded = data.isJuanMet; break;
                    case "wanted8": seeded = data.johnSmithMetDay >= 0; break;
                    case "serpico": seeded = data.serpicoLetterDelivered; break;
                    case "eleanor": seeded = data.eleanorHelpedTimes > 0 || data.eleanorArrested || data.eleanorUncleReported || data.eleanorConclusionDay >= 0; break;
                    case "lun": seeded = data.lunAddictionLevel > 0 || data.officerLunArrested; break;
                    case "georgio": seeded = data.georgioNuclearWasteVisited || data.nuclearWasteDumped > 0; break;
                }
            }
            if (seeded)
            {
                ModHelper.SetModDataInt(MOD_ID, TrackKey(character.Id, "met"), 1);
                return true;
            }
            return false;
        }

        /// <summary>面板是否仍打开（F7 二次按下时用于关闭）。</summary>
        public bool IsPanelOpen()
        {
            return panelWindow != null && panelWindow.root != null;
        }

        /// <summary>关闭面板。</summary>
        public void ClosePanel()
        {
            if (IsPanelOpen())
            {
                panelWindow.Close();
            }
            panelWindow = null;
        }

        public bool CapturingHotkey => capturingHotkey;

        public void CancelHotkeyCapture()
        {
            capturingHotkey = false;
        }

        public void HandleCaptureInput()
        {
            if (!capturingHotkey)
            {
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                capturingHotkey = false;
                log.Log("已取消改键。");
                OpenPanel("reset");
                return;
            }
            if (!Input.anyKeyDown)
            {
                return;
            }
            foreach (KeyCode key in Enum.GetValues(typeof(KeyCode)))
            {
                if (key == KeyCode.Escape || key == KeyCode.None)
                {
                    continue;
                }
                if (Input.GetKeyDown(key))
                {
                    KeyBindHelper.Set(HOTKEY_BINDING_ID, key);
                    KeyBindHelper.Save();
                    capturingHotkey = false;
                    log.Log("热键已改为：" + KeyBindHelper.KeyName(key));
                    OpenPanel("reset");
                    return;
                }
            }
        }

        /// <summary>弹出"重置全部角色"的二次确认窗口。</summary>
        private void OpenConfirmAllDialog()
        {
            try
            {
                CustomUIBuilder confirm = CustomUIManager.Window(CONFIRM_WINDOW_ID, T("确认", "Confirm"), "overlay");
                if (confirm == null)
                {
                    return;
                }
                confirm.SetCloseOnEscape();
                confirm.SetSize(420f, 200f);
                confirm.Center();
                confirm.AddWarning(T(
                    "确定要重置全部 " + Characters.Length + " 名角色吗？所有剧情进度、日期与排期都将回到初始状态；已获得的赏金与声望不会回退。",
                    "Reset ALL " + Characters.Length + " characters? Every storyline progress, date and schedule will return to its initial state. Rewards and reputation already earned are NOT reverted."));
                confirm.BeginRow(8f, TextAnchor.MiddleCenter);
                confirm.AddButton(T("确认重置", "Confirm reset"), () =>
                {
                    ResetAll();
                    CustomUIWindow w = confirm.Handle;
                    if (w != null)
                    {
                        w.Close();
                    }
                });
                confirm.Last.SetFlexible(1f, 0f);
                confirm.AddButton(T("取消", "Cancel"), () =>
                {
                    CustomUIWindow w = confirm.Handle;
                    if (w != null)
                    {
                        w.Close();
                    }
                });
                confirm.Last.SetFlexible(1f, 0f);
                confirm.End();
                confirm.Show();
            }
            catch (Exception ex)
            {
                log.Warning("确认窗口打开失败：" + ex.Message);
            }
        }

        public void OpenPanel()
        {
            OpenPanel("reset");
        }

        /// <summary>打开/重建重置面板。page: "reset"（重置表）或 "info"（到来逻辑说明）。</summary>
        public void OpenPanel(string page)
        {
            if (PlayerStore.Instance == null || PlayerStore.Instance.storeClientManager == null)
            {
                log.Warning("需要先载入存档、进入店铺后才能重置。");
                return;
            }
            CustomUIBuilder builder = CustomUIManager.Window(WINDOW_ID, T("通缉人物状态重置", "Wanted Character Reset"));
            if (builder == null)
            {
                log.Warning("当前界面不支持打开自定义窗口，请进入店铺场景后再按 F7。");
                return;
            }
            builder.SetCloseOnEscape();
            builder.SetSize(560f, 700f);
            builder.Center();
            builder.SetDraggable(true);

            bool isResetPage = page == "reset";
            bool isInfoPage = page == "info";

            builder.AddSpace(6f);
            // 顶部分页行：重置 | 重置后的到来逻辑 | 刷新状态 | 关于 | 语言切换
            builder.BeginRow(6f, TextAnchor.MiddleCenter);
            builder.AddButton(T("重置面板", "Reset panel"), () => OpenPanel("reset"));
            builder.Last.SetFlexible(1f, 0f);
            builder.Last.SetInteractable(!isResetPage);
            builder.AddButton(T("重置后的到来逻辑", "Arrival logic"), () => OpenPanel("info"));
            builder.Last.SetFlexible(1f, 0f);
            builder.Last.SetInteractable(!isInfoPage);
            builder.AddButton(T("刷新状态", "Refresh"), () => OpenPanel(page));
            builder.Last.SetFlexible(1f, 0f);
            builder.AddButton(T("关于", "About"), () => OpenPanel("about"));
            builder.Last.SetFlexible(1f, 0f);
            builder.Last.SetInteractable(page != "about");
            builder.AddButton(T("EN", "中文"), () =>
            {
                useEnglishNames = !useEnglishNames;
                OpenPanel(page);
            });
            builder.Last.SetFlexible(0.7f, 0f);
            builder.End();
            builder.AddSpace(10f);

            if (isResetPage)
            {
                builder.AddWarning(T(
                    "重置后该角色的全部剧情进度、特殊日期与排期都会回到初始状态；已获得的赏金与声望不会回退。",
                    "Resetting rolls the character's storyline progress, dates and schedules back to their initial state. Rewards and reputation already earned are NOT reverted."));
                builder.AddSpace(10f);
                builder.BeginScroll(400f);
                foreach (Character character in Characters)
                {
                    Character captured = character;
                    builder.BeginRow(6f, TextAnchor.MiddleCenter);
                    // 第一列：重置状态按钮（样式与尺寸完全一致，点击不关窗）
                    builder.AddButton(T("重置状态", "Reset state"), () => ResetCharacter(captured));
                    builder.Last.SetFixedWidth(120f);
                    if (builder.Last.text != null)
                    {
                        builder.Last.text.alignment = TextAlignmentOptions.Center;
                    }
                    // 第二列：名称文字（纯展示，语言切换用顶部分页栏按钮）
                    builder.AddLabel(GetName(captured));
                    builder.Last.SetFixedWidth(170f);
                    if (builder.Last.text != null)
                    {
                        builder.Last.text.alignment = TextAlignmentOptions.Center;
                    }
                    builder.Last.SetTextColor(new Color(0.93f, 0.95f, 1f));
                    // 第三列：状态文字（不可点击，点"刷新状态"更新）
                    string statusKey = GetStatusKey(captured);
                    builder.AddLabel(GetStatusDisplay(captured, statusKey));
                    builder.Last.SetFixedWidth(190f);
                    if (builder.Last.text != null)
                    {
                        builder.Last.text.alignment = TextAlignmentOptions.Center;
                    }
                    builder.Last.SetTextColor(StatusColorByKey(statusKey));
                    builder.End();
                }
                builder.End();
                // 重置全部角色：位于第一列下方，点击弹出二次确认窗口
                builder.BeginRow(6f);
                builder.AddButton(T("重置全部角色", "Reset all characters"), () => OpenConfirmAllDialog());
                builder.Last.SetFixedWidth(244f);
                if (builder.Last.text != null)
                {
                    builder.Last.text.alignment = TextAlignmentOptions.Center;
                }
                builder.End();
            }
            else if (isInfoPage)
            {
                builder.BeginScroll(500f);
                builder.AddLabel(T(
                    "随机通缉犯（詹姆斯·贝利 / 屠夫 / 亚瑟·拉弗勒 / 李北文 / 胡安 / 约翰·史密斯 / 勒鲁瓦）：回到随机池后，第 5 天（跳过序章的开局）或第 14 天（正常开局）起，按 4% 起步、每天 +2%、满 16 天必来的节奏上门。",
                    "Random wanted criminals (James Bailey / The Butcher / Arthur Lafleur / Li Beiwen / Juan / John Smith / Leroy): back in the random pool, they arrive from day 5 (intro-skipped starts) or day 14 (normal starts), starting at 4% and +2% per day, guaranteed after 16 days."));
                builder.AddLabel(T(
                    "重置是内存操作：需经过一次游戏存档（过一天/睡觉）才写入存档文件。",
                    "Resets are in-memory: pass one save cycle (sleep / close the day) to write them to the save file."));
                foreach (Character character in Characters)
                {
                    Dictionary<string, string> notes = useEnglishNames ? ArrivalNotesEn : ArrivalNotes;
                    string note;
                    if (!notes.TryGetValue(character.Id, out note))
                    {
                        note = T("无特殊排期。", "No special schedule.");
                    }
                    builder.AddLabel(GetName(character) + "：" + note);
                }
                builder.End();
            }
            else
            {
                // 关于页：仓库信息与版本信息
                builder.AddSpace(6f);
                builder.AddLabel(T("通缉人物状态重置", "Wanted Character Reset"));
                builder.AddLabel(T(
                    "版本 v" + MOD_VERSION + " · 作者 lzxinfp-iiii · 开源协议 MIT",
                    "Version v" + MOD_VERSION + " · by lzxinfp-iiii · MIT License"));
                builder.AddLabel(T("仓库地址：", "Repository:"));
                builder.AddLabel(REPO_URL);
                builder.AddButton(T("复制仓库链接", "Copy repository link"), () =>
                {
                    GUIUtility.systemCopyBuffer = REPO_URL;
                    log.Log("仓库链接已复制到剪贴板。");
                });
                builder.AddLabel(T(
                    "本 mod 仅使用官方 Modding API，不修改任何游戏文件；许可证只覆盖 mod 自身的原创代码。",
                    "Built only with the official modding API; no game files are modified. The license covers only this mod's original code."));
                builder.AddSpace(8f);
                builder.AddLabel(T(
                    "本 mod 开发由 DSH 与 DeepSeek-V4-Pro 提供技术支持，已在 0.46D 版本（2026-11-28 最新版）人工验证所有已收录人物均可正常重置并出现，但不保证人物后续剧情完全不受影响，如有问题请到代码仓库发起 issue，或在创意工坊留言。",
                    "Developed with technical support from DSH and DeepSeek-V4-Pro. All included characters were manually verified on game version 0.46D (latest as of 2026-11-28) to reset and reappear correctly, but later storyline behavior is not guaranteed to be completely unaffected. Report issues on the GitHub repository, or leave a comment on the Workshop."));
            }

            // 底部信息行：左下角=今日通缉人物，右下角=热键修改（仅重置页显示）
            builder.AddFlexibleSpace();
            builder.BeginRow(6f, TextAnchor.MiddleCenter);
            builder.AddLabel(T("今日通缉人物：", "Today's wanted: ") + GetTodayWantedList());
            builder.Last.SetFlexible(1f, 0f);
            if (isResetPage)
            {
                KeyCode currentKey = KeyBindHelper.Get(HOTKEY_BINDING_ID);
                string hotkeyText = capturingHotkey
                    ? T("等待按键…（Esc 取消）", "Press a key… (Esc to cancel)")
                    : T("热键：" + KeyBindHelper.KeyName(currentKey) + "（点击修改）", "Hotkey: " + KeyBindHelper.KeyName(currentKey) + " (click to change)");
                builder.AddButton(hotkeyText, () =>
                {
                    capturingHotkey = !capturingHotkey;
                    OpenPanel(page);
                });
                builder.Last.SetFixedWidth(250f);
                if (builder.Last.text != null)
                {
                    builder.Last.text.alignment = TextAlignmentOptions.Center;
                }
                if (capturingHotkey && builder.Last.text != null)
                {
                    builder.Last.text.color = new Color(1f, 0.85f, 0.3f);
                }
            }
            builder.End();

            builder.OnClose(() => panelWindow = null);
            panelWindow = builder.Show();
        }

        /// <summary>读取某人物当前状态键（面板第三列显示用）。</summary>
        private string GetStatusKey(Character character)
        {
            try
            {
                PlayerStore store = PlayerStore.Instance;
                if (store == null)
                {
                    return "unknown";
                }
                StoreClientData data = store.storeClientData;
                bool posterClosed = !string.IsNullOrEmpty(character.PosterId) && store.wantedStatus != null
                    && store.wantedStatus.TryGetValue(character.PosterId, out int pv) && pv == 1;
                bool met = IsMet(character);
                bool queued = IsQueued(character.Id);

                switch (character.Id)
                {
                    case "wanted1":
                    case "wanted2":
                    case "wanted7":
                    case "wanted8":
                        if (posterClosed) return "reported";
                        if (met) return "open";
                        if (queued) return "skipped";
                        return "never";
                    case "wanted3":
                    case "wanted4":
                    case "wanted6":
                    case "wanted9":
                        if (posterClosed) return "reported";
                        if (met) return "open";
                        if (queued) return "skipped";
                        return runPredatesMod ? "unknown" : "never";
                    case "wanted5":
                        if (posterClosed) return "reported";
                        if (data != null && data.louCapturedDay >= 0) return "captured";
                        if (LouOperativeHelper.IsLouGamesStopped()) return "done";
                        if (met) return "open";
                        if (queued) return "skipped";
                        return "never";
                    case "serpico":
                        if (SerpicoStoryline.IsReported()) return "reported";
                        if (data != null && data.serpicoLetterDelivered && !SerpicoStoryline.IsFed()
                            && StoreStation.Instance != null
                            && StoreStation.Instance.dayCounter > StorylineSchedule.StartDay("serpico") + 8 + 3 + data.serpicoFoodExtraDays)
                        {
                            return "dead";
                        }
                        if (store.wantedStatus != null && store.wantedStatus.TryGetValue("serpicoConclusion", out int cv) && cv == 1)
                        {
                            return "done";
                        }
                        if (met) return "progress";
                        if (queued) return "skipped";
                        if (StoreStation.Instance != null && StoreStation.Instance.dayCounter < StorylineSchedule.StartDay("serpico"))
                        {
                            return "never";
                        }
                        return runPredatesMod ? "unknown" : "never";
                    case "eleanor":
                        if (data != null && data.isEleanorDead) return "dead";
                        if (data != null && data.eleanorArrested) return "arrested";
                        if (data != null && data.eleanorUncleReported) return "uncle";
                        if (data != null && data.eleanorConclusionDay >= 0) return "done";
                        if (met) return "open";
                        if (queued) return "skipped";
                        if (StoreStation.Instance != null && StoreStation.Instance.dayCounter < StorylineSchedule.StartDay("eleanor"))
                        {
                            return "never";
                        }
                        return runPredatesMod ? "unknown" : "never";
                    case "lun":
                        if (data != null && data.officerLunArrested) return "arrested";
                        if (met) return "open";
                        if (queued) return "skipped";
                        if (StoreStation.Instance != null && StoreStation.Instance.dayCounter < StorylineSchedule.StartDay("lun"))
                        {
                            return "never";
                        }
                        return runPredatesMod ? "unknown" : "never";
                    case "blackmailer":
                        return StartingPerk.IsBlackmail() ? "progress" : "done";
                    case "aug":
                        if (store.isAugEnded) return "done";
                        if (store.isAugIntroduced) return "progress";
                        return "never";
                    case "georgio":
                        if (met) return "progress";
                        if (queued) return "skipped";
                        if (StoreStation.Instance != null && StoreStation.Instance.dayCounter < StorylineSchedule.StartDay("georgio"))
                        {
                            return "never";
                        }
                        return runPredatesMod ? "unknown" : "never";
                    default:
                        return posterClosed ? "reported" : "open";
                }
            }
            catch (Exception ex)
            {
                log.Warning("读取 " + character.Id + " 状态失败：" + ex.Message);
                return "unknown";
            }
        }

        /// <summary>状态键 → 显示文字（中/英）。</summary>
        private static string StatusText(string key)
        {
            switch (key)
            {
                case "reported": return T("已举报/抓获", "Reported/Captured");
                case "never": return T("未出现", "Never appeared");
                case "skipped": return T("来过但未遇见", "Came, not met");
                case "open": return T("未举报", "Not reported");
                case "progress": return T("未举报（进行中）", "Not reported (in progress)");
                case "arrested": return T("已被捕", "Arrested");
                case "captured": return T("已被擒", "Captured");
                case "dead": return T("已死亡", "Dead");
                case "done": return T("已了结", "Concluded");
                case "uncle": return T("叔叔已被举报", "Uncle reported");
                default: return T("未知", "Unknown");
            }
        }

        /// <summary>第三列的最终显示文字；改造人额外附上当前威胁值。</summary>
        private static string GetStatusDisplay(Character character, string statusKey)
        {
            if (character.Id == "aug")
            {
                if (statusKey == "progress")
                {
                    int threat = (PlayerStore.Instance != null) ? PlayerStore.Instance.augPresence : 0;
                    return T("进行中 · 威胁值 ", "Active · threat ") + threat;
                }
                if (statusKey == "done")
                {
                    return StatusText("done");
                }
                return StatusText("never");
            }
            return StatusText(statusKey);
        }

        /// <summary>状态键对应的显示颜色。</summary>
        private static Color StatusColorByKey(string key)
        {
            switch (key)
            {
                case "never": return new Color(0.62f, 0.62f, 0.66f);
                case "skipped": return new Color(0.95f, 0.85f, 0.35f);
                case "open":
                case "progress": return new Color(0.45f, 0.85f, 0.45f);
                case "reported": return new Color(0.95f, 0.35f, 0.3f);
                case "arrested":
                case "captured": return new Color(1f, 0.62f, 0.25f);
                case "dead": return new Color(0.75f, 0.2f, 0.2f);
                case "done": return new Color(0.5f, 0.65f, 1f);
                case "uncle": return new Color(1f, 0.5f, 0.35f);
                default: return new Color(0.75f, 0.75f, 0.75f);
            }
        }

        /// <summary>按客户标识符查找所属角色（用于"今日通缉人物"映射）。</summary>
        internal static Character FindCharacter(string clientId)
        {
            if (string.IsNullOrEmpty(clientId))
            {
                return null;
            }
            Character exact = Array.Find(Characters, c => c.ClientIds != null && Array.IndexOf(c.ClientIds, clientId) >= 0);
            if (exact != null)
            {
                return exact;
            }
            // 前缀兜底一：海报 id 前缀（wanted5morning → 卢、wanted4Normal → 奥丁……）
            Character byPoster = Array.Find(Characters, c => !string.IsNullOrEmpty(c.PosterId)
                && clientId.StartsWith(c.PosterId, StringComparison.Ordinal));
            if (byPoster != null)
            {
                return byPoster;
            }
            // 前缀兜底二：剧情线家族前缀
            string lower = clientId.ToLowerInvariant();
            if (lower.StartsWith("eleanor"))
            {
                return FindById("eleanor");
            }
            if (lower.StartsWith("officerlun") || lower.StartsWith("lun"))
            {
                return FindById("lun");
            }
            if (lower.StartsWith("serpico") || lower.StartsWith("georgioserpico"))
            {
                return FindById("serpico");
            }
            if (lower.StartsWith("lou"))
            {
                return FindById("wanted5");
            }
            return null;
        }

        private static Character FindById(string id)
        {
            return Array.Find(Characters, c => c.Id == id);
        }

        /// <summary>
        /// 今日通缉人物（确定性清单）：当天已到店 + 排队未到店的全部列出，带状态标记。
        /// 名单在每天开门（GenerateClient）时由游戏生成，未开门前无法确定。
        /// </summary>
        private string GetTodayWantedList()
        {
            try
            {
                PlayerStore store = PlayerStore.Instance;
                if (store == null)
                {
                    return T("无", "None");
                }
                if (store.storeState == PlayerStore.StoreState.MORNING)
                {
                    return T("尚未开门（今日名单未生成）", "Shop not open yet (list not generated)");
                }
                List<string> arrived = new List<string>();
                List<string> pending = new List<string>();
                HashSet<string> seen = new HashSet<string>();

                void Add(StoreClient client, bool alreadyArrived)
                {
                    if (client == null)
                    {
                        return;
                    }
                    // 面板收录人物（按 ClientIds 匹配，涵盖塞尔皮科等无通缉标记的剧情访客）；
                    // 未收录的人物则只认 isWanted 标记。
                    Character character = FindCharacter(client.identifier);
                    if (character == null && !client.isWanted)
                    {
                        return;
                    }
                    string key = (character != null) ? character.Id : client.identifier;
                    if (!seen.Add(key))
                    {
                        return;
                    }
                    string name = (character != null)
                        ? GetName(character)
                        : ((!string.IsNullOrEmpty(client.realName)) ? client.realName : client.identifier);
                    if (alreadyArrived)
                    {
                        arrived.Add(name);
                    }
                    else
                    {
                        pending.Add(name);
                    }
                }

                // 1. 当前柜台上的通缉客户（已到店）
                if (store.currentClientInstance != null)
                {
                    Add(store.currentClientInstance.GetClientBlueprint(), alreadyArrived: true);
                }
                // 2. 今天排队中、尚未叫到的通缉客户（未到店）
                if (store.storeClientManager != null && store.storeClientManager.clientStack != null)
                {
                    foreach (StoreClient client in store.storeClientManager.clientStack)
                    {
                        Add(client, alreadyArrived: false);
                    }
                }
                // 3. 今天已到访、已离开的（官方只记录最后一位）
                if (store.wantedPersonVisitedToday)
                {
                    Character character = FindCharacter(store.wantedPersonVisitedId);
                    string name = (character != null)
                        ? GetName(character)
                        : ((!string.IsNullOrEmpty(store.wantedPersonVisitedName)) ? store.wantedPersonVisitedName : null);
                    if (name != null)
                    {
                        string key = (character != null) ? character.Id : store.wantedPersonVisitedId;
                        if (seen.Add(key))
                        {
                            arrived.Add(name);
                        }
                    }
                }

                List<string> parts = new List<string>();
                foreach (string name in arrived)
                {
                    parts.Add(name + T("（已到店）", " (arrived)"));
                }
                foreach (string name in pending)
                {
                    parts.Add(name + T("（未到店）", " (not arrived)"));
                }
                return (parts.Count == 0) ? T("无", "None") : string.Join("、", parts);
            }
            catch (Exception ex)
            {
                log.Warning("读取今日通缉人物失败：" + ex.Message);
                return T("无", "None");
            }
        }

        /// <summary>按 id 重置（命令入口）。</summary>
        public string ResetCharacterById(string characterId)
        {
            if (string.IsNullOrEmpty(characterId))
            {
                characterId = "all";
            }
            string id = characterId.Trim().ToLowerInvariant();
            if (id == "all")
            {
                ResetAll();
                return "已重置全部角色。";
            }
            Character character = Array.Find(Characters, c => c.Id == id);
            if (character == null)
            {
                return "未知角色 '" + characterId + "'。可用：all / wanted1-wanted9 / serpico / eleanor / lun";
            }
            return ResetCharacter(character) ? "已重置 " + character.DisplayName + "。" : "重置失败，详见日志。";
        }

        /// <summary>重置全部角色（只做一次存档备份）。</summary>
        public void ResetAll()
        {
            string backupLabel = BackupSave();
            if (backupLabel == null)
            {
                log.Error("重置全部已取消：存档备份失败（请检查磁盘空间与权限后重试）。");
                return;
            }
            foreach (Character character in Characters)
            {
                ResetCharacter(character, skipBackup: true);
            }
            ShowBackupToast(backupLabel);
        }

        /// <summary>
        /// 重置前自动备份：把当前存档复制为备份文件，并用游戏自身的导入逻辑
        /// 注册成新的存档槽位（名称「备份 <时间戳>」，读档界面直接可见可载入）。
        /// 返回备份显示名；失败返回 null。
        /// </summary>
        private string BackupSave()
        {
            try
            {
                PlayerStore store = PlayerStore.Instance;
                if (store == null)
                {
                    return null;
                }
                string dir = Application.persistentDataPath;
                string source = Path.Combine(dir, "save_" + store.saveSlotId + ".es3");
                if (!File.Exists(source))
                {
                    log.Warning("找不到当前存档文件：" + source);
                    return null;
                }
                string stamp = DateTime.Now.ToString("yyyy-MM-dd-HH-mm");
                string backupPath = Path.Combine(dir, "backup_" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".es3");
                File.Copy(source, backupPath, overwrite: false);
                int newSlot = SaveFiles.ImportFromFile(backupPath);
                if (newSlot >= 0)
                {
                    try
                    {
                        SavePreviewData preview = SavePreviewData.GenerateData();
                        preview.slotId = newSlot;
                        preview.customName = "备份 " + stamp;
                        ES3.Save("preview_" + newSlot, preview, "saves_index.es3");
                        SaveUIManager.UpdateCacheEntry(newSlot, preview);
                    }
                    catch (Exception ex)
                    {
                        log.Warning("设置备份槽位名称失败（不影响备份文件）：" + ex.Message);
                    }
                }
                else
                {
                    log.Warning("备份槽位注册失败（备份文件已保存，下次打开读档界面时游戏会自动注册为新槽位）。");
                }
                return "备份 " + stamp;
            }
            catch (Exception ex)
            {
                log.Error("存档备份失败：" + ex.Message);
                return null;
            }
        }

        /// <summary>备份完成的提示小窗（2.5 秒后自动关闭）。</summary>
        private void ShowBackupToast(string backupLabel)
        {
            try
            {
                CustomUIBuilder toast = CustomUIManager.Window(BACKUP_TOAST_ID, T("已备份存档", "Save backed up"), "overlay");
                if (toast == null)
                {
                    return;
                }
                toast.SetCloseOnEscape(false);
                toast.SetSize(420f, 100f);
                toast.Center();
                toast.AddLabel(T(
                    "当前存档已备份为新槽位「" + backupLabel + "」，可在读档界面加载恢复。",
                    "The current save was backed up as a new slot \"" + backupLabel + "\" and can be loaded from the load menu."));
                CustomUIWindow window = toast.Show();
                ModHelper.Delay(MOD_ID, 2.5f, () =>
                {
                    if (window != null && window.root != null)
                    {
                        window.Close();
                    }
                });
            }
            catch (Exception ex)
            {
                log.Warning("备份提示小窗失败：" + ex.Message);
            }
        }

        /// <summary>重置单个角色的全部状态（默认先自动备份存档）。</summary>
        public bool ResetCharacter(Character character, bool skipBackup = false)
        {
            PlayerStore store = PlayerStore.Instance;
            if (store == null)
            {
                log.Warning("当前没有已载入的存档，无法重置。");
                return false;
            }
            StoreClientManager manager = store.storeClientManager;
            if (manager == null)
            {
                log.Warning("客户管理器尚未初始化，无法重置。");
                return false;
            }
            string backupLabel = null;
            if (!skipBackup)
            {
                backupLabel = BackupSave();
                if (backupLabel == null)
                {
                    log.Error("重置已取消：存档备份失败（请检查磁盘空间与权限后重试）。");
                    return false;
                }
            }
            try
            {
                if (!string.IsNullOrEmpty(character.PosterId) && store.wantedStatus != null)
                {
                    store.wantedStatus.Remove(character.PosterId);
                }
                if (manager.arrestedClients != null && character.ClientIds != null)
                {
                    manager.arrestedClients.RemoveAll(id => Array.IndexOf(character.ClientIds, id) >= 0);
                }
                if (!string.IsNullOrEmpty(character.PoolId) && manager.possibleRandomWantedClient != null
                    && !manager.possibleRandomWantedClient.Contains(character.PoolId))
                {
                    manager.possibleRandomWantedClient.Add(character.PoolId);
                }
                RemoveTrackedIds(manager.clientTracker, character.ClientIds);
                RemoveTrackedIds(manager.permanentClientTracker, character.ClientIds);
                RemoveTrackedIds(manager.uniqueClientTracker, character.ClientIds);
                RemoveQueuedClients(store, character.ClientIds);
                if (character.EventIds != null && StoreStation.Instance != null && StoreStation.Instance.storeEventManager != null)
                {
                    foreach (string eventId in character.EventIds)
                    {
                        StoreStation.Instance.storeEventManager.RemoveAllEvent(eventId);
                    }
                }
                if (character.ResetFields != null && store.storeClientData != null)
                {
                    character.ResetFields(store.storeClientData);
                }
                ClearTracking(character);
                if (character.Extra != null)
                {
                    character.Extra();
                }
                log.Log("已重置 " + character.DisplayName + " 的全部剧情状态（排期、事件、日期标记已回到初始状态）。");
                if (backupLabel != null)
                {
                    ShowBackupToast(backupLabel);
                }
                return true;
            }
            catch (Exception ex)
            {
                log.Error("重置 " + character.DisplayName + " 失败：" + ex.Message);
                return false;
            }
        }

        private static void RemoveTrackedIds(Dictionary<string, int> tracker, string[] ids)
        {
            if (tracker == null || ids == null)
            {
                return;
            }
            foreach (string id in ids)
            {
                tracker.Remove(id);
            }
        }

        private static void RemoveQueuedClients(PlayerStore store, string[] ids)
        {
            if (store.futurStoreClientIdQueue == null || store.futurStoreClientDayQueue == null || ids == null)
            {
                return;
            }
            for (int i = store.futurStoreClientIdQueue.Count - 1; i >= 0; i--)
            {
                if (Array.IndexOf(ids, store.futurStoreClientIdQueue[i]) >= 0)
                {
                    store.futurStoreClientIdQueue.RemoveAt(i);
                    store.futurStoreClientDayQueue.RemoveAt(i);
                }
            }
        }

        [Command("wanted-reset", "重置指定通缉角色的全部剧情进度；参数：all / wanted1-wanted9 / serpico / eleanor / lun", Platform.AllPlatforms, MonoTargetType.Single)]
        public static string WantedResetCommand(string characterId = "all")
        {
            if (instance == null)
            {
                return "[通缉人物状态重置] Mod 未运行。";
            }
            return instance.ResetCharacterById(characterId);
        }
    }

    /// <summary>
    /// 挂在常驻 GameObject 上：轮询热键（开/关面板）、改键捕获、
    /// 以及观察柜台客户变化记录"已遇见"。
    /// </summary>
    public class WantedResetBehavior : MonoBehaviour
    {
        private WantedResetMod owner;
        private StoreClientInstance lastSeenClientInstance;

        public void Init(WantedResetMod mod)
        {
            owner = mod;
        }

        private void Update()
        {
            if (owner == null)
            {
                return;
            }

            // 1. 遇见追踪：柜台客户发生变化且非空 → 记录该人物"已遇见"
            PlayerStore store = PlayerStore.Instance;
            if (store != null)
            {
                StoreClientInstance current = store.currentClientInstance;
                if (current != null && current != lastSeenClientInstance)
                {
                    lastSeenClientInstance = current;
                    StoreClient blueprint = current.GetClientBlueprint();
                    if (blueprint != null)
                    {
                        WantedResetMod.Character character = WantedResetMod.FindCharacter(blueprint.identifier);
                        if (character != null)
                        {
                            WantedResetMod.MarkMet(character.Id);
                        }
                    }
                }
                if (current == null)
                {
                    lastSeenClientInstance = null;
                }
            }

            // 2. 改键捕获：吃掉下一次按键（Esc 取消）
            if (owner.CapturingHotkey)
            {
                owner.HandleCaptureInput();
                return;
            }

            // 3. 热键开/关面板（游戏自身在捕获按键时让位）
            if (KeyBindHelper.IsCapturing)
            {
                return;
            }
            if (KeyBindHelper.GetKeyDown(WantedResetMod.HOTKEY_BINDING_ID))
            {
                if (owner.IsPanelOpen())
                {
                    owner.ClosePanel();
                }
                else
                {
                    owner.OpenPanel();
                }
            }
        }
    }
}
