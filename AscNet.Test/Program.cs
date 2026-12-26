Warning: truncated output (original token count: 470694)
... 834197 bytes omitted ...

using AscNet.Common.MsgPack;
using AscNet.Common.Util;
using AscNet.Common;
using Inventory = AscNet.Common.Database.Inventory;
using AscNet.GameServer;
using AscNet.GameServer.Handlers;
using AscNet.GameServer.Game;
using AscNet.Table.V2.share.newactivitycalendar;
using AscNet.SDKServer.Models;
using AscNet.Table.V2.share.guide;
using AscNet.Table.V2.share.partner;
using AscNet.Table.V2.share.fuben;
using AscNet.Table.V2.client.fuben.arena;
using AscNet.Table.V2.share.fuben.arena;
using AscNet.Table.V2.share.fuben.bossactivity;
using AscNet.Table.V2.share.chat;
using AscNet.Table.V2.share.fuben.mainline;
using AscNet.Table.V2.share.fuben.mainline2;
using AscNet.Table.V2.share.task;
using MainLineChapterTable = AscNet.Table.V2.share.fuben.mainline.ChapterTable;
using AscNet.Table.V2.share.exhibition;
using AscNet.Table.V2.share.reward;
using AscNet.Table.V2.share.character;
using AscNet.Table.V2.share.character.grade;
using AscNet.Table.V2.share.character.skill;
using AscNet.Table.V2.share.character.quality;
using AscNet.Table.V2.share.character.enhanceskill;
using AscNet.Table.V2.share.equip;
using AscNet.Table.V2.share.equip.equipguide;
using AscNet.Table.V2.share.config;
using AscNet.Table.V2.share.team;
using AscNet.Table.V2.share.attrib;
using AscNet.Table.V2.share.item;
using AscNet.Table.V2.share.signin;
using AscNet.Table.V2.share.fashion;
using AscNet.Table.V2.share.player;
using AscNet.Table.V2.share.robot;
using AscNet.Table.V2.client.draw;
using AscNet.Table.V2.share.trust;
using AscNet.Table.V2.share.alarmclock;
using AscNet.Table.V2.share.dormitory.furniture;
using MessagePack;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using MongoDB.Driver;
using MongoDB.Bson;
using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using System.Buffers.Binary;
using System.Net.Sockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Net;
using System.Text;
using LoginTask = AscNet.Common.MsgPack.NotifyTaskData.NotifyTaskDataTaskData.NotifyTaskDataTaskDataTask;

namespace AscNet.Test
{
    internal partial class Program
    {
        private static readonly long[] ExpectedRetroFestivalInfoIds = [24, 29, 23, 25, 30, 27];
        private static readonly (long Id, long StartTime, long EndTime)[] ExpectedRetroFestivalDisplayTimeLimitControls =
        [
            (24, 1565222400, 1889308800),
            (29, 1612432800, 1658483940),
            (23, 1556532000, 1632995940),
            (25, 1612432800, 1889308800),
            (27, 1643259600, 1644469200)
        ];
        private const long ExpectedRetroFestivalOngoingTimeLimitControlId = 30;
        private const long ExpectedRetroFestivalOngoingStartTime = 1664445600;

        static void Main(string[] args)
        {
            try
            {
                UseResourceWorkingDirectory();
                keepGoing = args.Contains("--keep-going");
                // Score expectations must not depend on the install-wide /warzone dmg settings.
                AscNet.GameServer.Handlers.ArenaLocalScoreSettings.PathOverride =
                    Path.Combine(Path.GetTempPath(), $"ascnet-test-{Environment.ProcessId}-none.local.json");
                if (args.Contains("--profile-compat-only"))
                {
                    ValidateProfileCompatibility();
                    return;
                }
                if (args.Contains("--cerberus-game-compat-only"))
                {
                    ValidateCerberusGameCompatibility();
                    return;
                }
                if (args.Contains("--maintainer-action-compat-only"))
                {
                    ValidateMaintainerActionCompatibility();
                    return;
                }
                if (args.Contains("--conditions-tasks-only"))
                {
                    ValidateConditionsAndTasksCompatibility();
                    return;
                }
                if (args.Contains("--login-resilience-only"))
                {
                    ValidateLoginResilience();
                    return;
                }
                if (args.Contains("--sky-tower-only"))
                {
                    ValidateSkyTowerCompatibility();
                    return;
                }
                if (args.Contains("--dlc-relink-70-only"))
                {
                    ValidateDlcRelink70Compatibility();
                    return;
                }
                if (args.Contains("--cn-sdk-config-only"))
                {
                    ValidateKuroSdkCompatibilityEndpoints().GetAwaiter().GetResult();
                    ValidateCnSdkConfiguration().GetAwaiter().GetResult();
                    ValidateRegionalConfigTab();
                    return;
                }
                if (args.Contains("--notice-aliases-only"))
                {
                    ValidateNoticeAliases().GetAwaiter().GetResult();
                    return;
                }
                if (args.Contains("--cn-sdk-login-only"))
                {
                    ValidateCnSdkLogin().GetAwaiter().GetResult();
                    return;
                }
                if (args.Contains("--big-world-skygarden-only"))
                {
                    RunBigWorldSkyGardenCompatibility();
                    return;
                }
                if (args.Contains("--big-world-archive-only"))
                {
                    ValidateBigWorldArchive();
                    return;
                }
                if (args.Contains("--big-world-quest-only"))
                {
                    ValidateBigWorldQuest();
                    return;
                }
                if (args.Contains("--big-world-quest-coverage-only"))
                {
                    ValidateBigWorldQuestCoverage();
                    return;
                }
                if (args.Contains("--big-world-quest-sweep-only"))
                {
                    ValidateBigWorldQuestSweep();
                    return;
                }
                if (args.Contains("--big-world-interaction-only"))
                {
                    ValidateBigWorldInteraction();
                    ValidateBigWorldInviteDoor();
                    return;
                }
                if (args.Contains("--big-world-hotfix-only"))
                {
                    ValidateBigWorldHotfix();
                    return;
                }
                if (args.Contains("--big-world-actions-only"))
                {
                    ValidateBigWorldActions();
                    return;
                }
                if (args.Contains("--big-world-task-only"))
                {
                    ValidateBigWorldTask();
                    return;
                }
                if (args.Contains("--big-world-49-only"))
                {
                    ValidateBigWorld49Scenes();
                    return;
                }
                if (args.Contains("--commander-only"))
                {
                    ValidateCommanderCompatibility();
                    return;
                }
                if (args.Contains("--anniversary-preheating-only"))
                {
                    ValidateAnniversaryPreHeatingCompatibility();
                    return;
                }
                if (args.Contains("--version49-events-only"))
                {
                    ValidateVersion49EventAvailability();
                    return;
                }
                if (args.Contains("--v70-core-only"))
                {
                    ValidateV70CoreCompatibility();
                    return;
                }
                if (args.Contains("--region-text-requests-only"))
                {
                    ValidateRegionTextRequests();
                    return;
                }
                if (args.Contains("--shop-names-only"))
                {
                    ValidateShopNames();
                    return;
                }
                if (args.Contains("--version49-memory-shop-only"))
                {
                    ValidateVersion49MemoryShop();
                    return;
                }
                if (args.Contains("--bounty-challenge-only"))
                {
                    ValidateBountyChallenge();
                    return;
                }
                if (args.Contains("--equipment-one-click-shops-only"))
                {
                    ValidateEquipmentOneClickShops();
                    return;
                }
                if (args.Contains("--memory-login-and-bulk-feed-only"))
                {
                    ValidateMemoryLoginAndBulkFeed();
                    return;
                }
                if (args.Contains("--partner-quick-upgrade-only"))
                {
                    ValidatePartnerQuickUpgrade();
                    return;
                }
                if (args.Contains("--equipment-one-click-upgrade-only"))
                {
                    ValidateEquipmentOneClickUpgrade();
                    return;
                }
                if (args.Contains("--draw-rules-only"))
                {
                    ValidateDrawRules();
                    return;
                }
                if (args.Contains("--draw-canliver-only"))
                {
                    ValidateDrawCanLiverActivityId();
                    return;
                }
                if (args.Contains("--startup-pushes-only"))
                {
                    ValidateStartupPushesCompatibility();
                    return;
                }
                if (args.Contains("--guild-compat-only"))
                {
                    ValidateGuildMembershipCompatibility();
                    ValidateGuildIdentityCompatibility();
                    ValidateGuildEconomyCompatibility();
                    ValidateGuildBossCompatibility();
                    ValidateGuildWarCompatibility();
                    ValidateGuildDormCompatibility();
                    return;
                }
                if (args.Contains("--guild-core-compat-only"))
                {
                    ValidateGuildMembershipCompatibility();
                    ValidateGuildIdentityCompatibility();
                    ValidateGuildEconomyCompatibility();
                    return;
                }
                if (args.Contains("--guild-boss-compat-only"))
                {
                    ValidateGuildBossCompatibility();
                    return;
                }
                if (args.Contains("--guild-war-compat-only"))
                {
                    ValidateGuildWarCompatibility();
                    return;
                }
                if (args.Contains("--guild-dorm-compat-only") || args.Contains("--guild-dorm-rooms-compat-only"))
                {
                    ValidateGuildDormCompatibility();
                    return;
                }
                if (args.Contains("--loading-option-compat-only"))
                {
                    ValidateLoadingOptionCompatibility();
                    return;
                }
                if (args.Contains("--purchases-compat-only"))
                {
                    ValidatePurchasesCompatibility();
                    return;
                }
                if (args.Contains("--store-purchases-only"))
                {
                    ValidateStorePurchases();
                    return;
                }
                if (args.Contains("--cn-first-pay-only"))
                {
                    ValidateCnFirstPayCompatibility();
                    return;
                }
                if (args.Contains("--wheelchair-manual-compat-only"))
                {
                    ValidateWheelchairManualFullCompatibility();
                    return;
                }
                if (args.Contains("--wheelchair-manual-purchases-only"))
                {
                    ValidateWheelchairManualPurchaseCompatibility();
                    return;
                }
                if (args.Contains("--wheelchair-manual-tasks-only"))
                {
                    ValidateWheelchairManualNaturalTaskCompatibility();
                    return;
                }
                if (args.Contains("--wheelchair-manual-power-only"))
                {
                    ValidateWheelchairManualPowerTaskCompatibility();
                    return;
                }
                if (args.Contains("--wheelchair-manual-bp-only"))
                {
                    ValidateWheelchairManualBattlePassCompatibility();
                    return;
                }
                if (args.Contains("--wheelchair-manual-lotto-only"))
                {
                    ValidateWheelchairManualLottoCompatibility();
                    return;
                }
                if (args.Contains("--wheelchair-manual-guides-only"))
                {
                    ValidateWheelchairManualGuideCompatibility();
                    return;
                }
                if (args.Contains("--wheelchair-manual-guild-only"))
                {
                    ValidateWheelchairManualGuildCompatibility();
                    return;
                }
                if (args.Contains("--chat-report-compat-only"))
                {
                    ValidateReportBanChatCompatibility();
                    return;
                }
                if (args.Contains("--first-batch-safety-only"))
                {
                    ValidatePacketInputSafety();
                    ValidateSdkInputSafety().GetAwaiter().GetResult();
                    ValidateTablePerformanceCompatibility();
                    return;
                }
                if (args.Contains("--table-reader-concurrency-only"))
                {
                    ValidateTableReaderConcurrency();
                    return;
                }
                if (args.Contains("--dorm-compat-only"))
                {
                    ValidateDormCompatibility();
                    ValidateDormDispatchAllCompatibility();
                    return;
                }
                if (args.Contains("--dorm-dispatch-compat-only"))
                {
                    ValidateDormDispatchAllCompatibility();
                    return;
                }
                if (args.Contains("--ultima-awaken-compat-only"))
                {
                    ValidateUltimaAwakenCompatibility();
                    return;
                }
                if (args.Contains("--awareness-compat-only"))
                {
                    ValidateAwarenessCompatibility();
                    return;
                }
                if (args.Contains("--assign-compat-only"))
                {
                    ValidateAssignCompatibility();
                    return;
                }
                if (args.Contains("--bfrt-compat-only"))
                {
                    ValidateBfrtCompatibility();
                    return;
                }
                if (args.Contains("--trpg-only"))
                {
                    ValidateTrpgCompatibility();
                    return;
                }
                if (args.Contains("--trpg-core-only"))
                {
                    ValidateTrpgCoreCompatibility();
                    return;
                }
                if (args.Contains("--trpg-maze-only"))
                {
                    ValidateTrpgMazeCompatibility();
                    return;
                }
                if (args.Contains("--trpg-shop-boss-only"))
                {
                    ValidateTrpgShopBossCompatibility();
                    return;
                }
                if (args.Contains("--trial-compat-only"))
                {
                    ValidateTrialCompatibility();
                    return;
                }
                if (args.Contains("--golden-vortex-compat-only"))
                {
                    ValidateGoldenVortexCompatibility();
                    return;
                }
                if (args.Contains("--task-progress-only"))
                {
                    ValidateTaskProgressCompatibility();
                    return;
                }
                if (args.Contains("--character-task-progress-only"))
                {
                    ValidateCharacterTaskProgressCompatibility();
                    return;
                }
                if (args.Contains("--security-validation-only"))
                {
                    ValidateSecurityValidationConcurrency();
                    return;
                }
                if (args.Contains("--p2p-only")) { ValidateP2P(); return; }
                if (args.Contains("--dbtool-demo-seed")) { SeedDbToolDemo(); return; }
                if (args.FirstOrDefault(arg => arg == "--dbtool-only" || arg.StartsWith("--dbtool-only=")) is { } dbTool)
                {
                    ValidateDbTool(dbTool == "--dbtool-only" ? null : dbTool["--dbtool-only=".Length..]);
                    return;
                }
                if (args.Contains("--public-hosting-only"))
                {
                    ValidatePublicHostingHardening();
                    return;
                }
                if (args.Contains("--hot-path-perf-only"))
                {
                    ValidateHotPathPerfAndIndexes();
                    return;
                }
                if (args.Contains("--structural-invariants-only"))
                {
                    ValidateStructuralInvariants();
                    return;
                }
                if (args.Contains("--equip-task-progress-only"))
                {
                    ValidateEquipTaskProgressCompatibility();
                    return;
                }
                if (args.Contains("--sweep-task-progress-only"))
                {
                    ValidateSweepTaskProgressCompatibility();
                    return;
                }
                if (args.Contains("--shop-task-progress-only"))
                {
                    ValidateShopTaskProgressCompatibility();
                    return;
                }
                if (args.Contains("--draw-task-progress-only"))
                {
                    ValidateDrawTaskProgressCompatibility();
                    return;
                }
                if (args.Contains("--partner-story-only"))
                {
                    ValidatePartnerStoryCompatibility();
                    return;
                }
                if (args.Contains("--course-only"))
                {
                    ValidateCourseCompatibility();
                    return;
                }
                if (args.Contains("--login-stall-only"))
                {
                    ValidateLoginStallCompatibility();
                    return;
                }
                if (args.Contains("--region-tables-only"))
                {
                    ValidateRegionTablesCompatibility();
                    return;
                }
                if (args.Contains("--equip-guide-goal-only"))
                {
                    ValidateEquipGuideGoalCompatibility();
                    return;
                }
                if (args.Contains("--feedback-fixes-only"))
                {
                    Step("ValidateUnhandledRequestAnswered", () => ValidateUnhandledRequestAnswered());
                    Step("ValidateOldSaveExtraElements", () => ValidateOldSaveExtraElements());
                    Step("ValidateStrongholdRuneList", () => ValidateStrongholdRuneList());
                    return;
                }
                if (args.Contains("--stronghold-cycle-only"))
                {
                    ValidateStrongholdCycle();
                    return;
                }
                if (args.Contains("--stronghold-sweep-only"))
                {
                    ValidateStrongholdSweepCompatibility();
                    ValidateStrongholdRelatedFightCompatibility();
                    return;
                }
                if (args.Contains("--stronghold-compat-only"))
                {
                    ValidateStrongholdCompatibility();
                    ValidateStrongholdRolloverCompatibility();
                    return;
                }
                if (args.Contains("--stronghold-rollover-compat-only"))
                {
                    ValidateStrongholdRolloverCompatibility();
                    return;
                }
                if (args.Contains("--simulate-train-compat-only"))
                {
                    ValidateSimulateTrainCompatibility();
                    return;
                }
                if (args.Contains("--reward-quantity-only"))
                {
                    ValidateRewardQuantities();
                    return;
                }
                if (args.Contains("--passport-tasks-only"))
                {
                    ValidatePassportTasks();
                    return;
                }
                if (args.Contains("--passport-weekly-only"))
                {
                    ValidatePassportWeekly();
                    return;
                }
                if (args.Contains("--reset-boundary-only"))
                {
                    ValidateResetBoundary();
                    return;
                }
                if (args.Contains("--transfinite-anchor-achievement-only"))
                {
                    ValidateTransfiniteAnchorAchievementCompatibility();
                    return;
                }
                if (args.Contains("--transfinite-anchor-repair-only"))
                {
                    ValidateTransfiniteAnchorRepair();
                    return;
                }
                if (args.Contains("--transfinite-prefight-only"))
                {
                    ValidateTransfinitePreFightCompatibility();
                    return;
                }
                if (args.Contains("--transfinite-compat-only"))
                {
                    ValidateTransfiniteCompatibility();
                    return;
                }
                if (args.Contains("--character-progression-compat-only"))
                {
                    ValidateCharacterProgressionPersistenceCompatibility();
                    ValidateCharacterEnhanceSkillTableBackedCompatibility();
                    return;
                }
                if (args.Contains("--version-48-frames-only"))
                {
                    ValidateVersion48Frames();
                    return;
                }
                if (args.Contains("--version-48-audio-only"))
                {
                    RunAudioPlayerUpgradeCompatibility();
                    return;
                }
                if (args.Contains("--version-48-draw-cub-compat-only"))
                {
                    ValidateVersion48DrawCubCompatibility();
                    ValidateItemBuyAssetCompatibility();
                    return;
                }
                if (args.Contains("--version-48-equipment-cosmetics-only"))
                {
                    ValidateVersion48EquipmentCosmetics();
                    ValidateFashionSuitRewardCompatibility();
                    ValidateWeaponOverrunCompatibility();
                    return;
                }
                if (args.Contains("--date-alive-task-progress-only"))
                {
                    ValidateDateALiveTaskProgressCompatibility();
                    return;
                }
                if (args.Contains("--team-recommend-only"))
                {
                    ValidateTeamRecommendCompatibility();
                    ValidateTeamRecommendGlobalStandings();
                    return;
                }
                if (args.Contains("--honor-level-only"))
                {
                    ValidateHonorLevelCompatibility();
                    return;
                }
                if (args.Contains("--account-command-only"))
                {
                    ValidateAccountCommandCompatibility();
                    return;
                }
                if (args.Contains("--fangkuai-only"))
                {
                    RunFangKuaiCompatibility();
                    return;
                }
                if (args.Contains("--punishaar-only"))
                {
                    RunPunishaarCompatibility();
                    return;
                }
                if (args.Contains("--stage-general-skill-ban-only"))
                {
                    ValidateStageGeneralSkillBanCompatibility();
                    return;
                }
                if (args.Contains("--equipment-slot-notifications-only"))
                {
                    ValidateEquipmentSlotNotifications();
                    return;
                }
                if (args.Contains("--non-fate-policy-only"))
                {
                    ValidateVersion48DrawCubCompatibility();
                    ValidateItemBuyAssetCompatibility();
                    ValidateEnvelopeCatchUpAndReissue();
                    ValidateTeamRecommendGlobalStandings();
                    ValidateMissingCalendarAscNetPolicy();
                    ValidateCosmicDailyTasks();
                    RunMineSweepingCompatibility();
                    RunFangKuaiCompatibility();
                    RunPunishaarCompatibility();
                    ValidateEquipmentSlotNotifications();
                    ValidateTransfiniteTowerBoundary();
                    ValidateTransfiniteTowerRanking();
                    ValidateTransfiniteTowerProgression();
                    ValidateChatBoardRewardGrants();
                    ValidateRequiemNirvatiaTagBuffChecks();
                    return;
                }
                if (args.Contains("--transfinite-tower-boundary-only"))
                {
                    ValidateTransfiniteTowerBoundary();
                    ValidateTransfiniteTowerRanking();
                    ValidateTransfiniteTowerProgression();
                    return;
                }
                if (args.Contains("--character-command-only"))
                {
                    ValidateCharacterCommandCompatibility();
                    return;
                }
                if (args.Contains("--weapon-coating-ids-only"))
                {
                    ValidateWeaponCoatingIdSpace();
                    return;
                }
                if (args.Contains("--coating-gacha-48-only"))
                {
                    ValidateCoatingGacha48Compatibility();
                    ValidateBackgroundRewardGrants();
                    return;
                }
                if (args.Contains("--version-48-content-only"))
                {
                    ValidateVersion48MainLine43();
                    ValidateVersion48BossTrialWindows();
                    ValidateBossActivityCompatibility();
                    ValidateRosterLife48Compatibility();
                    ValidateVersion48GuideCompletion();
                    ValidateVersion48EventPanelTasks();
                    ValidateVersion48AffectionStoryTask();
                    ValidateFestivalExperimentClearRelogin();
                    ValidateVersion48TeachingTreasureClaims();
                    ValidateCoatingGacha48Compatibility();
                    ValidateBackgroundRewardGrants();
                    return;
                }
                if (args.Contains("--version-48-compat-only"))
                {
                    ValidateVersion48Frames();
                    RunAudioPlayerUpgradeCompatibility();
                    ValidateVersion47CharacterCompatibility();
                    ValidateStageGeneralSkillBanCompatibility();
                    ValidateVersion48DrawCubCompatibility();
                    ValidateItemBuyAssetCompatibility();
                    ValidateDateALiveTaskProgressCompatibility();
                    ValidateVersion48EquipmentCosmetics();
                    ValidateFashionSuitRewardCompatibility();
                    ValidateWeaponOverrunCompatibility();
                    ValidateVersion47EventCompatibility();
                    ValidateEnvelopeCatchUpAndReissue();
                    ValidateVersion47ActivityCompatibility();
                    ValidateVersion47SignInCompatibility();
                    ValidatePassportCompatibility();
                    ValidateTeamRecommendCompatibility();
                    ValidateTeamRecommendGlobalStandings();
                    ValidateMissingCalendarAscNetPolicy();
                    ValidateCosmicDailyTasks();
                    RunMineSweepingCompatibility();
                    ValidateEquipmentSlotNotifications();
                    RunFangKuaiCompatibility();
                    RunPunishaarCompatibility();
                    ValidateTransfiniteTowerBoundary();
                    ValidateTransfiniteTowerRanking();
                    ValidateTransfiniteTowerProgression();
                    ValidateChatBoardRewardGrants();
                    ValidateStudyCharacterCompatibility();
                    ValidateStudyProgressionCompatibility();
                    ValidateVersion48MainLine43();
                    ValidateVersion48BossTrialWindows();
                    ValidateBossActivityCompatibility();
                    ValidateRosterLife48Compatibility();
                    ValidateVersion48GuideCompletion();
                    ValidateVersion48EventPanelTasks();
                    ValidateVersion48AffectionStoryTask();
                    ValidateFestivalExperimentClearRelogin();
                    ValidateVersion48TeachingTreasureClaims();
                    ValidateCoatingGacha48Compatibility();
                    ValidateBackgroundRewardGrants();
                    return;
                }
                if (args.Contains("--version-47-character-compat-only"))
                {
                    ValidateVersion47CharacterCompatibility();
                    return;
                }
                if (args.Contains("--version-47-draw-cub-compat-only"))
                {
                    ValidateVersion47DrawCubCompatibility();
                    return;
                }
                if (args.Contains("--version-47-events-compat-only"))
                {
                    ValidateVersion47EventCompatibility();
                    return;
                }
                if (args.Contains("--version-47-activity-compat-only"))
                {
                    ValidateVersion47ActivityCompatibility();
                    return;
                }
                if (args.Contains("--version-47-sign-in-compat-only"))
                {
                    ValidateVersion47SignInCompatibility();
                    return;
                }
                if (args.Contains("--version-47-new-handlers-only"))
                {
                    RunAudioPlayerCompatibility();
                    ValidateGuildWarPopupActionCompatibility();
                    ValidateVersion47ConcertStartCompatibility();
                    return;
                }
                if (args.Contains("--version-47-compat-only"))
                {
                    ValidateVersion47CharacterCompatibility();
                    ValidateVersion47DrawCubCompatibility();
                    ValidateVersion47EventCompatibility();
                    ValidateVersion47ActivityCompatibility();
                    ValidateVersion47SignInCompatibility();
                    RunAudioPlayerCompatibility();
                    ValidateGuildWarPopupActionCompatibility();
                    ValidateVersion47ConcertStartCompatibility();
                    return;
                }
                if (args.Contains("--reform-only"))
                {
                    ValidateReformCompatibility();
                    return;
                }

                if (args.Contains("--arena-forge-only"))
                {
                    ValidateArenaForge();
                    return;
                }
                if (args.Contains("--mentor-only"))
                {
                    ValidateMentorCompatibility();
                    return;
                }
                if (args.Contains("--event-tasks-only"))
                {
                    ValidateEventTasksCompatibility();
                    return;
                }
                if (args.Contains("--pacman2-only"))
                {
                    ValidatePacMan2Compatibility();
                    return;
                }
                if (args.Contains("--same-color-game-compat-only"))
                {
                    ValidateSameColorGameCompatibility();
                    return;
                }
                if (args.Contains("--version-46-activity-compat-only"))
                {
                    ValidateVersion46ActivityCompatibility();
                    return;
                }
                if (args.Contains("--version-46-compat-only"))
                {
                    ValidateVersion46BootstrapCompatibility();
                    ValidateVersion46ProtocolCompatibility();
                    ValidateVersion46ActivityCompatibility();
                    return;
                }
                if (args.Contains("--free-notice-only"))
                {
                    ValidateFreeNotice();
                    return;
                }
                if (args.Contains("--mail-compat-only"))
                {
                    ValidateVersion46MailCompatibility();
                    return;
                }
                if (args.Contains("--portrait-compat-only"))
                {
                    ValidatePortraitCompatibility();
                    return;
                }
                if (args.Contains("--client-version-compat-only"))
                {
                    ValidateClientVersionRequestCompatibility();
                    return;
                }
                if (args.Contains("--version-46-bootstrap-only"))
                {
                    ValidateVersion46BootstrapCompatibility();
                    return;
                }


                if (args.Contains("--theatre6-compat-only"))
                {
                    ValidateTheatre6Compatibility();
                    return;
                }

                if (args.Contains("--theatre6-visibility-only"))
                {
                    ValidateTheatre6Visibility();
                    return;
                }

                if (args.Contains("--missing-feature-compat-only"))
                {
                    ValidateMissingFeatureCompatibility();
                    return;
                }
                if (args.Contains("--member-target-local-policy-only"))
                {
                    ValidateMemberTargetLocalPolicy();
                    return;
                }
                if (args.Contains("--draw-compat-only"))
                {
                    ValidateDrawCompatibility();
                    return;
                }
                if (args.Contains("--draw-catalog-only"))
                {
                    ValidateVersion46TableDrivenDrawCatalog();
                    return;
                }

                if (args.Contains("--notify-login-compat-only"))
                {
                    ValidateNotifyLoginCurrentClientCompatibilityShape();
                    return;
                }

                if (args.Contains("--team-prefab-compat-only"))
                {
                    ValidateTeamPrefabCompatibility();
                    return;
                }

                if (args.Contains("--pre-fight-position-compat-only"))
                {
                    ValidatePreFightPositionCompatibility();
                    return;
                }

                if (args.Contains("--robot-deployment-fashion-compat-only"))
                {
                    ValidateRobotDeploymentFashionCompatibility();
                    return;
                }
                if (args.Contains("--robot-partner-fight-data-only"))
                {
                    ValidateRobotPartnerFightData();
                    return;
                }
                if (args.Contains("--segment-check-fight-compat-only"))
                {
                    ValidateSegmentCheckFightCompatibility();
                    return;
                }

                if (args.Contains("--fight-restart-compat-only"))
                {
                    ValidateFightRestartCompatibility();
                    return;
                }

                if (args.Contains("--partner-skill-wear-compat-only"))
                {
                    ValidatePartnerSkillWearCompatibility();
                    return;
                }

                if (args.Contains("--partner-compose-compat-only"))
                {
                    ValidatePartnerComposeCompatibility();
                    return;
                }
                if (args.Contains("--partner-decompose-compat-only"))
                {
                    ValidatePartnerDecomposeCompatibilitySuite();
                    return;
                }
                if (args.Contains("--partner-decompose-real-mongo-only"))
                {
                    ValidatePartnerDecomposeRealMongoDurability();
                    return;
                }



                string? liveResonanceUid = args.FirstOrDefault(value =>
                    value.StartsWith("--verify-live-resonance-uid=", StringComparison.Ordinal));
                if (liveResonanceUid is not null)
                {
                    ValidateLiveResonanceRelog(long.Parse(liveResonanceUid.Split('=', 2)[1]));
                    return;
                }

                if (args.Contains("--weapon-fashion-unlock-compat-only"))
                {
                    ValidateWeaponFashionUnlockCompatibility();
                    return;
                }
                if (args.Contains("--weapon-fashion-use-compat-only"))
                {
                    ValidateWeaponFashionUseCompatibility();
                    return;
                }
                if (args.Contains("--equip-resonance-compat-only"))
                {
                    ValidateEquipResonanceCompatibility();
                    return;
                }

                if (args.Contains("--weapon-overrun-compat-only"))
                {
                    ValidateWeaponOverrunCompatibility();
                    return;
                }

                if (args.Contains("--login-account-compat-only"))
                {
                    ValidateLoginAccountCompatibility();
                    return;
                }
                if (args.Contains("--android-compat-only"))
                {
                    string? expectedDb = Environment.GetEnvironmentVariable("ASCNET_TEST_EXPECT_DB");
                    if (expectedDb is not null && (AscNet.Common.Common.config.Database.Name != expectedDb
                        || AscNet.Common.Common.db.DatabaseNamespace.DatabaseName != expectedDb
                        || AscNet.Common.Common.config.Database.Host != "127.0.0.1"
                        || AscNet.Common.Common.config.Database.Port != 27771))
                        throw new InvalidDataException("Android test database is not the isolated test database.");
                    ValidateAndroidSdkConfig().GetAwaiter().GetResult();
                    ValidateAndroidNotifyLoginSerializer();
                    ValidateAndroidConfigTab().GetAwaiter().GetResult();
                    ValidateNoticeAliases().GetAwaiter().GetResult();
                    ValidateAndroidLocalModeAccounts().GetAwaiter().GetResult();
                    ValidateAndroidGateTcpLogin().GetAwaiter().GetResult();
                    ValidateGateLoginCompatibility().GetAwaiter().GetResult();
                    return;
                }
                if (args.Contains("--android-sdk-config-only"))
                {
                    ValidateAndroidSdkConfig().GetAwaiter().GetResult();
                    ValidateKuroSdkCompatibilityEndpoints().GetAwaiter().GetResult();
                    return;
                }
                if (args.Contains("--gate-login-compat-only"))
                {
                    ValidateGateLoginCompatibility().GetAwaiter().GetResult();
                    return;
                }
                if (args.Contains("--daily-sign-in-compat-only"))
                {
                    ValidateSignInDailyRewardCompatibility();
                    return;
                }
                if (args.Contains("--big-world-street-only"))
                {
                    ValidateBigWorldStreet();
                    return;
                }
                if (args.Contains("--scene-command-only"))
                {
                    ValidateSceneCommandCompatibility();
                    return;
                }

                if (args.Contains("--session-framing-compat-only"))
                {
                    ValidateSessionClientLoopFramingCompatibility();
                    return;
                }
                if (args.Contains("--mongo-metrics-compat-only"))
                {
                    ValidateMongoCommandMetricsCompatibility();
                    return;
                }
                if (args.Contains("--session-idle-timeout-compat-only"))
                {
                    AssertIdleClientSessionTimesOut();
                    return;
                }


                if (args.Contains("--big-world-character-only"))
                {
                    ValidateBigWorldCharacter();
                    return;
                }

                if (args.Contains("--stage-bookmark-compat-only"))
                {
                    ValidateStageBookmarkCompatibility();
                    return;
                }

                if (args.Contains("--stage-reward-claims-compat-only"))
                {
                    ValidateStageRewardClaimsCompatibility();
                    return;
                }

                if (args.Contains("--mainline2-exhibition-compat-only"))
                {
                    ValidateMainLine2UpdateExhibitionChapterCompatibility();
                    return;
                }

                if (args.Contains("--mainline2-main-treasure-compat-only"))
                {
                    ValidateNotifyLoginCurrentClientCompatibilityShape();
                    ValidateMainLine2LoginDataBsonCompatibility();
                    ValidateMainLine2ReceiveMainTreasureCompatibility();
                    return;
                }

                if (args.Contains("--mainline2-message-state-compat-only"))
                {
                    ValidateMainLine2MessageStateUpdateCompatibility();
                    return;
                }

                if (args.Contains("--mainline-luosaita-enter-compat-only"))
                {
                    ValidateMainLineLuosaitaEnterCompatibility();
                    return;
                }

                if (args.Contains("--mainline-treasure-reward-compat-only"))
                {
                    ValidateMainLineTreasureRewardCompatibility();
                    return;
                }

                if (args.Contains("--gather-awaken-reward-compat-only"))
                {
                    ValidateGatherAwakenRewardCompatibility();
                    return;
                }

                if (args.Contains("--boss-single-login-compat-only"))
                {
                    ValidateBossSingleLoginCompatibilityShape();
                    ValidateBossSingleLoginRollover();
                    ValidateBossSingleSharedTimestampBoundary();
                    ValidateBossSingleReconnectStageSnapshot();
                    return;
                }

                if (args.Contains("--boss-activity-compat-only"))
                {
                    ValidateBossActivityCompatibility();
                    return;
                }

                if (args.Contains("--boss-score-rate-only"))
                {
                    ValidateBossSingleChallengeScoreRate();
                    return;
                }

                if (args.Contains("--arena-zone-rotation-only"))
                {
                    ValidateArenaZoneRotation();
                    return;
                }

                if (args.Contains("--arena-effect-zone-score-only"))
                {
                    ValidateArenaEffectZoneScore();
                    return;
                }

                if (args.Contains("--boss-single-compat-only"))
                {
                    ValidateBossSingleCompatibility();
                    ValidateBossSectionScoreProgress();
                    ValidateBossSingleIntensiveStageHydration();
                    ValidateBossSingleCycleStageScoreSync();
                    return;
                }

                if (args.Contains("--simulated-battlefield-compat-only"))
                {
                    ValidateSimulatedBattlefieldCompatibility();
                    return;
                }

                if (args.Contains("--gm-panel-spec-only"))
                {
                    ValidateGmPanelSpec();
                    return;
                }
                if (args.Contains("--account-command-only"))
                {
                    ValidateAccountCommandCompatibility();
                    return;
                }
                if (args.Contains("--honor-level-only"))
                {
                    ValidateHonorLevelCompatibility();
                    return;
                }
                if (args.Contains("--p2p-bridge-only"))
                {
                    ValidateP2PBridgeCompatibility();
                    return;
                }

                if (args.Contains("--warzone-command-only"))
                {
                    ValidateWarzoneZoneCommands();
                    return;
                }

                if (args.Contains("--ppc-command-only"))
                {
                    ValidateBossSingleIntensiveCommands();
                    ValidatePpcAttemptCommands();
                    return;
                }
                if (args.Contains("--cub-command-only"))
                {
                    ValidateCubCommands();
                    return;
                }
                if (args.Contains("--unlock-command-only"))
                {
                    ValidateUnlockCommand();
                    return;
                }
                if (args.Contains("--guild-command-only"))
                {
                    ValidateGuildCommand();
                    return;
                }
                if (args.Contains("--mode-score-tasks-only"))
                {
                    ValidateModeScoreTaskProgress();
                    return;
                }

                if (args.Contains("--guide-table-compat-only"))
                {
                    ValidateCurrentClientGuideTableCompatibility();
                    return;
                }

                if (args.Contains("--player-cost-time-upload-compat-only"))
                {
                    ValidatePlayerCostTimeUploadCompatibility();
                    return;
                }

                if (args.Contains("--record-player-point-compat-only"))
                {
                    ValidateRecordPlayerPointCompatibility();
                    return;
                }

                if (args.Contains("--player-gender-compat-only"))
                {
                    ValidatePlayerGenderCompatibility();
                    return;
                }

                if (args.Contains("--board-mutual-push-compat-only"))
                {
                    ValidateBoardMutualClientPushCompatibility();
                    return;
                }

                if (args.Contains("--character-switch-liberate-magic-compat-only"))
                {
                    ValidateCharacterSwitchLiberateMagicCompatibility();
                    return;
                }
                if (args.Contains("--character-switch-skill-compat-only"))
                {
                    ValidateCharacterSwitchSkillCompatibility();
                    return;
                }
                if (args.Contains("--character-gift-compat-only"))
                {
                    ValidateCharacterSendGiftCompatibility();
                    return;
                }



                if (args.Contains("--character-progression-persistence-compat-only"))
                {
                    ValidateCharacterProgressionPersistenceCompatibility();
                    return;
                }

                if (args.Contains("--character-skill-group-compat-only"))
                {
                    ValidateCharacterSkillGroupTableBackedCompatibility();
                    return;
                }
                if (args.Contains("--character-enhance-skill-compat-only"))
                {
                    ValidateCharacterEnhanceSkillTableBackedCompatibility();
                    return;
                }


                if (args.Contains("--exp-level-compat-only"))
                {
                    ValidateExpLevelCompatibility();
                    return;
                }

                if (args.Contains("--story-course-reward-compat-only"))
                {
                    ValidateStoryCourseRewardCompatibility();
                    return;
                }

                if (args.Contains("--hidden-stage-compat-only"))
                {
                    ValidateHiddenStageCompatibility();
                    return;
                }

                if (args.Contains("--prequel-reward-compat-only"))
                {
                    ValidatePrequelRewardCompatibility();
                    return;
                }

                if (args.Contains("--story-deploy-version-gap-compat-only"))
                {
                    ValidateStoryDeployVersionGapCompatibility();
                    return;
                }

                if (args.Contains("--study-character-compat-only"))
                {
                    ValidateStudyCharacterCompatibility();
                    return;
                }

                if (args.Contains("--teaching-stage-49-only"))
                {
                    ValidateTeachingStage49FightData();
                    return;
                }

                if (args.Contains("--study-progression-compat-only"))
                {
                    ValidateStudyProgressionCompatibility();
                    return;
                }
                if (args.Contains("--teaching-treasure-compat-only"))
                {
                    ValidateVersion48TeachingTreasureClaims();
                    return;
                }


                if (args.Contains("--fight-settle-retreat-compat-only"))
                {
                    ValidateFightSettleRetreatCompatibility();
                    return;
                }

                if (args.Contains("--fight-settle-achievement-compat-only"))
                {
                    ValidateFightSettleAchievementCompatibility();
                    return;
                }

                if (args.Contains("--pr2-quality-compat-only"))
                {
                    ValidatePr2QualityCompatibility();
                    return;
                }

                if (args.Contains("--equip-guide-compat-only"))
                {
                    ValidateEquipGuideSetTargetBehavior();
                    ValidateEquipGuidePutOnPositionsBehavior();
                    return;
                }

                if (args.Contains("--inventory-equip-compat-only"))
                {
                    ValidateInventoryEquipCompatibility();
                    return;
                }

                if (args.Contains("--equip-chip-recycle-compat-only"))
                {
                    ValidateEquipChipRecycleCompatibility();
                    return;
                }

                if (args.Contains("--equip-decompose-compat-only"))
                {
                    ValidateEquipDecomposeCompatibility();
                    return;
                }

                if (args.Contains("--jetavie-compat-only"))
                {
                    ValidateJetavieDaybreakTableCompatibility();
                    return;
                }

                if (args.Contains("--draw-compat-only"))
                {
                    ValidateDrawCompatibility();
                    return;
                }

                if (args.Contains("--item-use-compat-only"))
                {
                    ValidateItemUseCompatibility();
                    ValidateAutoUseGiftCompatibility();
                    return;
                }

                if (args.Contains("--inventory-max-count-compat-only"))
                {
                    ValidateInventoryMaxCountCompatibility();
                    return;
                }

                if (args.Contains("--item-exchange-compat-only"))
                {
                    ValidateItemExchangeCompatibility();
                    return;
                }

                if (args.Contains("--character-head-info-compat-only"))
                {
                    ValidateCharacterHeadInfoCompatibility();
                    return;
                }

                if (args.Contains("--fashion-random-active-compat-only"))
                {
                    ValidateFashionRandomActiveCompatibility();
                    return;
                }

                if (args.Contains("--fashion-suit-pool-save-compat-only"))
                {
                    ValidateFashionSuitPoolSaveCompatibility();
                    return;
                }
                if (args.Contains("--fashion-suit-reward-compat-only"))
                {
                    ValidateFashionSuitRewardCompatibility();
                    return;
                }
                if (args.Contains("--fashion-color-compat-only"))
                {
                    ValidateFashionColorCompatibility();
                    return;
                }

                if (args.Contains("--item-sell-compat-only"))
                {
                    ValidateItemSellCompatibility();
                    return;
                }

                if (args.Contains("--item-recycle-batch-compat-only"))
                {
                    ValidateItemRecycleBatchCompatibility();
                    return;
                }


                if (args.Contains("--auto-use-gift-compat-only") || args.Contains("--overclock-material-box-compat-only"))
                {
                    ValidateAutoUseGiftCompatibility();
                    return;
                }

                if (args.Contains("--chat-compat-only"))
                {
                    ValidateChatCompatibility();
                    return;
                }

                if (args.Contains("--command-compat-only"))
                {
                    ValidateCommandCompatibility();
                    return;
                }
                if (args.Contains("--equipment-storage-draw-compat-only"))
                {
                    ValidateEquipmentStorageDrawCompatibility();
                    return;
                }

                if (args.Contains("--archive-compat-only"))
                {
                    ValidateArchiveCompatibility();
                    return;
                }

                if (args.Contains("--favor-memory-compat-only"))
                {
                    ValidateFavorMemoryCompatibility();
                    return;
                }

                if (args.Contains("--partial-modes-compat-only"))
                {
                    ValidatePartialModesCompatibility();
                    return;
                }

                if (args.Contains("--misc-player-compat-only"))
                {
                    ValidateMiscPlayerCompatibility();
                    return;
                }

                if (args.Contains("--small-rewards-compat-only"))
                {
                    ValidateSmallRewardsCompatibility();
                    return;
                }

                if (args.Contains("--misc-system-compat-only"))
                {
                    ValidateMiscSystemCompatibility();
                    return;
                }

                if (args.Contains("--equip-partner-compat-only"))
                {
                    ValidateEquipPartnerCompatibility();
                    return;
                }
                if (args.Contains("--equip-command-only"))
                {
                    ValidateEquipCommand();
                    return;
                }
                if (args.Contains("--shop-refresh-compat-only"))
                {
                    ValidateShopRefreshCompatibility();
                    return;
                }
                if (args.Contains("--wardrobe-photo-compat-only"))
                {
                    ValidateWardrobePhotoCompatibility();
                    return;
                }

                if (args.Contains("--collection-misc-compat-only"))
                {
                    ValidateCollectionMiscCompatibility();
                    return;
                }

                if (args.Contains("--chat-social-compat-only"))
                {
                    ValidateChatSocialCompatibility();
                    return;
                }

                if (args.Contains("--friends-compat-only"))
                {
                    ValidateFriendsCompatibility();
                    return;
                }

                if (args.Contains("--weekly-activeness-compat-only"))
                {
                    ValidateWeeklyActivenessCompatibility();
                    return;
                }

                if (args.Contains("--shop-compat-only"))
                {
                    ValidateShopCompatibility();
                    return;
                }

                if (args.Contains("--passport-compat-only"))
                {
                    ValidatePassportCompatibility();
                    return;
                }
                if (args.Contains("--purchase-request-compat-only"))
                {
                    ValidateWheelchairManualPurchaseCompatibility();
                    return;
                }

                if (args.Contains("--missing-feature-compat-only"))
                {
                    ValidateMissingFeatureCompatibility();
                    return;
                }

                if (args.Contains("--retail-quick-wins-only"))
                {
                    ValidateRetailQuickWins();
                    return;
                }

                if (args.Contains("--bianca-theatre-compat-only"))
                {
                    ValidateBiancaTheatreCompatibility();
                    return;
                }

                if (args.Contains("--theatre-compat-only"))
                {
                    ValidateTheatreCompatibility();
                    return;
                }

                if (args.Contains("--theatre3-compat-only"))
                {
                    ValidateTheatre3Compatibility();
                    return;
                }

                if (args.Contains("--theatre4-compat-only"))
                {
                    ValidateTheatre4Compatibility();
                    return;
                }

                if (args.Contains("--theatre5-compat-only"))
                {
                    ValidateTheatre5Compatibility();
                    return;
                }

                if (args.Contains("--big-world-core-only"))
                {
                    ValidateBigWorldCore();
                    return;
                }

                if (args.Contains("--big-world-mainline-only"))
                {
                    ValidateBigWorldMainline();
                    return;
                }

                if (args.Contains("--current-client-notice-endpoints-only"))
                {
                    ValidateCurrentClientNoticeEndpoints().GetAwaiter().GetResult();
                    return;
                }

                if (args.Contains("--self-choice-lotto-notice-only"))
                {
                    ValidateSelfChoiceLottoScrollNotice().GetAwaiter().GetResult();
                    return;
                }

                if (args.Contains("--sync-read-game-notice-compat-only"))
                {
                    ValidateSyncReadGameNoticeRequestCompatibility();
                    return;
                }

                if (args.Contains("--lifetree-finish-process-compat-only"))
                {
                    ValidateLifeTreeFinishProcessRequestCompatibility();
                    return;
                }

                if (args.Contains("--steam-client-config-only"))
                {
                    ValidateSteamClientConfig();
                    return;
                }

                if (args.Contains("--character-tower-compat-only"))
                {
                    ValidateCharacterTowerCompatibility();
                    return;
                }

                if (args.Contains("--sdk-core-rpc-only"))
                {
                    ValidateSdkAndCoreRpcCompatibility();
                    return;
                }

                if (args.Contains("--relog-persistence-only"))
                {
                    ValidateRelogPersistenceCompatibility();
                    return;
                }

                if (args.Contains("--race-only")) { ValidateRaceCompatibility(); return; }

                Step("ValidateFreeNotice", () => ValidateFreeNotice());
                Step("ValidateSelfChoiceLottoScrollNotice", () => ValidateSelfChoiceLottoScrollNotice().GetAwaiter().GetResult());
                Step("ValidateCerberusGameCompatibility", () => ValidateCerberusGameCompatibility());
                Step("ValidateProfileCompatibility", () => ValidateProfileCompatibility());
                Step("ValidateTrpgCompatibility", () => ValidateTrpgCompatibility());
                Step("ValidateTrpgCoreCompatibility", () => ValidateTrpgCoreCompatibility());
                Step("ValidateTrpgMazeCompatibility", () => ValidateTrpgMazeCompatibility());
                Step("ValidateTrpgShopBossCompatibility", () => ValidateTrpgShopBossCompatibility());
                Step("ValidateMaintainerActionCompatibility", () => ValidateMaintainerActionCompatibility());
                Step("ValidateConditionsAndTasksCompatibility", () => ValidateConditionsAndTasksCompatibility());
                Step("ValidateSkyTowerCompatibility", () => ValidateSkyTowerCompatibility());
                Step("ValidateDlcRelink70Compatibility", () => ValidateDlcRelink70Compatibility());
                Step("ValidateUltimaAwakenCompatibility", () => ValidateUltimaAwakenCompatibility());
                Step("ValidateLoadingOptionCompatibility", () => ValidateLoadingOptionCompatibility());
                Step("ValidateDormDispatchAllCompatibility", () => ValidateDormDispatchAllCompatibility());
                Step("ValidatePacketInputSafety", () => ValidatePacketInputSafety());
                Step("ValidateReportBanChatCompatibility", () => ValidateReportBanChatCompatibility());
                Step("ValidateSdkInputSafety", () => ValidateSdkInputSafety().GetAwaiter().GetResult());
                Step("ValidateTablePerformanceCompatibility", () => ValidateTablePerformanceCompatibility());
                _ = JsonConvert.DeserializeObject<NotifyLogin>(File.ReadAllText(ResourcePath("Data", "NotifyLogin.json")))!;
                _ = JsonConvert.DeserializeObject<NotifyTaskData>(File.ReadAllText(ResourcePath("Data", "NotifyTaskData.json")))!;
                Step("ValidateNotifyLoginCurrentClientCompatibilityShape", () => ValidateNotifyLoginCurrentClientCompatibilityShape());
                Step("ValidateLoginAccountCompatibility", () => ValidateLoginAccountCompatibility());
                Step("ValidateSessionClientLoopFramingCompatibility", () => ValidateSessionClientLoopFramingCompatibility());
                Step("ValidateStageBookmarkCompatibility", () => ValidateStageBookmarkCompatibility());
                Step("ValidateStageRewardClaimsCompatibility", () => ValidateStageRewardClaimsCompatibility());
                Step("ValidateMainLine2UpdateExhibitionChapterCompatibility", () => ValidateMainLine2UpdateExhibitionChapterCompatibility());
                Step("ValidateMainLine2LoginDataBsonCompatibility", () => ValidateMainLine2LoginDataBsonCompatibility());
                Step("ValidateMainLine2ReceiveMainTreasureCompatibility", () => ValidateMainLine2ReceiveMainTreasureCompatibility());
                Step("ValidateMainLine2MessageStateUpdateCompatibility", () => ValidateMainLine2MessageStateUpdateCompatibility());
                Step("ValidateMainLineLuosaitaEnterCompatibility", () => ValidateMainLineLuosaitaEnterCompatibility());
                Step("ValidateMainLineTreasureRewardCompatibility", () => ValidateMainLineTreasureRewardCompatibility());
                Step("ValidateGatherAwakenRewardCompatibility", () => ValidateGatherAwakenRewardCompatibility());
                Step("ValidateTaskProgressCompatibility", () => ValidateTaskProgressCompatibility());
                Step("ValidateCharacterTaskProgressCompatibility", () => ValidateCharacterTaskProgressCompatibility());
                Step("ValidateSecurityValidationConcurrency", () => ValidateSecurityValidationConcurrency());
                Step("ValidateHotPathPerfAndIndexes", () => ValidateHotPathPerfAndIndexes());
                Step("ValidateEquipTaskProgressCompatibility", () => ValidateEquipTaskProgressCompatibility());
                Step("ValidateSweepTaskProgressCompatibility", () => ValidateSweepTaskProgressCompatibility());
                Step("ValidateShopTaskProgressCompatibility", () => ValidateShopTaskProgressCompatibility());
                Step("ValidateDrawTaskProgressCompatibility", () => ValidateDrawTaskProgressCompatibility());
                Step("ValidatePartnerStoryCompatibility", () => ValidatePartnerStoryCompatibility());
                Step("ValidateCourseCompatibility", () => ValidateCourseCompatibility());
                Step("ValidateEquipGuideGoalCompatibility", () => ValidateEquipGuideGoalCompatibility());
                Step("ValidateRegionTablesCompatibility", () => ValidateRegionTablesCompatibility());
                Step("ValidateLoginStallCompatibility", () => ValidateLoginStallCompatibility());
                Step("ValidateStrongholdSweepCompatibility", () => ValidateStrongholdSweepCompatibility());
                Step("ValidateStrongholdRelatedFightCompatibility", () => ValidateStrongholdRelatedFightCompatibility());
                Step("ValidateTransfiniteAnchorAchievementCompatibility", () => ValidateTransfiniteAnchorAchievementCompatibility());
                Step("ValidateTransfinitePreFightCompatibility", () => ValidateTransfinitePreFightCompatibility());
                Step("ValidateUnhandledRequestAnswered", () => ValidateUnhandledRequestAnswered());
                Step("ValidateOldSaveExtraElements", () => ValidateOldSaveExtraElements());
                Step("ValidateStrongholdRuneList", () => ValidateStrongholdRuneList());
                Step("ValidateStrongholdCycle", () => ValidateStrongholdCycle());
                Step("ValidateResetBoundary", () => ValidateResetBoundary());
                Step("ValidateRewardQuantities", () => ValidateRewardQuantities());
                Step("ValidateBossSingleChallengeScoreRate", () => ValidateBossSingleChallengeScoreRate());
                Step("ValidateArenaEffectZoneScore", () => ValidateArenaEffectZoneScore());
                Step("ValidateArenaZoneRotation", () => ValidateArenaZoneRotation());
                Step("ValidateTransfiniteAnchorRepair", () => ValidateTransfiniteAnchorRepair());
                Step("ValidatePassportTasks", () => ValidatePassportTasks());
                Step("ValidatePassportWeekly", () => ValidatePassportWeekly());
                Step("ValidateStrongholdRolloverCompatibility", () => ValidateStrongholdRolloverCompatibility());
                Step("ValidateBossSingleLoginCompatibilityShape", () => ValidateBossSingleLoginCompatibilityShape());
                Step("ValidateBossSingleLoginRollover", () => ValidateBossSingleLoginRollover());
                Step("ValidateBossSingleSharedTimestampBoundary", () => ValidateBossSingleSharedTimestampBoundary());
                Step("ValidateBossSingleReconnectStageSnapshot", () => ValidateBossSingleReconnectStageSnapshot());
                Step("ValidateBossActivityCompatibility", () => ValidateBossActivityCompatibility());
                Step("ValidateBossSingleCompatibility", () => ValidateBossSingleCompatibility());
                Step("ValidateBossSectionScoreProgress", () => ValidateBossSectionScoreProgress());
                Step("ValidateBossSingleIntensiveStageHydration", () => ValidateBossSingleIntensiveStageHydration());
                Step("ValidateBossSingleCycleStageScoreSync", () => ValidateBossSingleCycleStageScoreSync());
                Step("ValidateSimulatedBattlefieldCompatibility", () => ValidateSimulatedBattlefieldCompatibility());
                Step("ValidateGmPanelSpec", () => ValidateGmPanelSpec());
                Step("ValidateWarzoneZoneCommands", () => ValidateWarzoneZoneCommands());
                Step("ValidateBossSingleIntensiveCommands", () => ValidateBossSingleIntensiveCommands());
                Step("ValidatePpcAttemptCommands", () => ValidatePpcAttemptCommands());
                Step("ValidateCubCommands", () => ValidateCubCommands());
                Step("ValidateUnlockCommand", () => ValidateUnlockCommand());
                Step("ValidateGuildCommand", () => ValidateGuildCommand());
                Step("ValidateModeScoreTaskProgress", () => ValidateModeScoreTaskProgress());
                Step("ValidateCurrentClientGuideTableCompatibility", () => ValidateCurrentClientGuideTableCompatibility());
                Step("ValidateWheelchairManualFullCompatibility", () => ValidateWheelchairManualFullCompatibility());
                Step("ValidatePlayerCostTimeUploadCompatibility", () => ValidatePlayerCostTimeUploadCompatibility());
                Step("ValidateRecordPlayerPointCompatibility", () => ValidateRecordPlayerPointCompatibility());
                Step("ValidateBoardMutualClientPushCompatibility", () => ValidateBoardMutualClientPushCompatibility());
                Step("ValidatePlayerGenderCompatibility", () => ValidatePlayerGenderCompatibility());
                Step("ValidateCharacterSwitchLiberateMagicCompatibility", () => ValidateCharacterSwitchLiberateMagicCompatibility());
                Step("ValidateCharacterSwitchSkillCompatibility", () => ValidateCharacterSwitchSkillCompatibility());
                Step("ValidateCharacterSendGiftCompatibility", () => ValidateCharacterSendGiftCompatibility());
                Step("ValidateTeamPrefabCompatibility", () => ValidateTeamPrefabCompatibility());
                Step("ValidatePreFightPositionCompatibility", () => ValidatePreFightPositionCompatibility());
                Step("ValidateRobotDeploymentFashionCompatibility", () => ValidateRobotDeploymentFashionCompatibility());
                Step("ValidateRobotPartnerFightData", () => ValidateRobotPartnerFightData());
                Step("ValidateSegmentCheckFightCompatibility", () => ValidateSegmentCheckFightCompatibility());
                Step("ValidateFightRestartCompatibility", () => ValidateFightRestartCompatibility());
                Step("ValidatePartnerDecomposeCompatibilitySuite", () => ValidatePartnerDecomposeCompatibilitySuite());

                Step("ValidateCharacterProgressionPersistenceCompatibility", () => ValidateCharacterProgressionPersistenceCompatibility());
                Step("ValidateCharacterSkillGroupTableBackedCompatibility", () => ValidateCharacterSkillGroupTableBackedCompatibility());
                Step("ValidateCharacterEnhanceSkillTableBackedCompatibility", () => ValidateCharacterEnhanceSkillTableBackedCompatibility());
                Step("ValidateExpLevelCompatibility", () => ValidateExpLevelCompatibility());
                Step("ValidateStoryCourseRewardCompatibility", () => ValidateStoryCourseRewardCompatibility());
                Step("ValidatePrequelRewardCompatibility", () => ValidatePrequelRewardCompatibility());
                Step("ValidateHiddenStageCompatibility", () => ValidateHiddenStageCompatibility());
                Step("ValidateStoryDeployVersionGapCompatibility", () => ValidateStoryDeployVersionGapCompatibility());
                Step("ValidateStudyCharacterCompatibility", () => ValidateStudyCharacterCompatibility());
                Step("ValidateStudyProgressionCompatibility", () => ValidateStudyProgressionCompatibility());
                Step("ValidateTeachingStage49FightData", () => ValidateTeachingStage49FightData());
                Step("ValidateFightSettleRetreatCompatibility", () => ValidateFightSettleRetreatCompatibility());
                Step("ValidateFightSettleAchievementCompatibility", () => ValidateFightSettleAchievementCompatibility());
                Step("ValidatePr2QualityCompatibility", () => ValidatePr2QualityCompatibility());
                Step("ValidateInventoryEquipCompatibility", () => ValidateInventoryEquipCompatibility());
                Step("ValidateEquipDecomposeCompatibility", () => ValidateEquipDecomposeCompatibility());
                Step("ValidateEquipChipRecycleCompatibility", () => ValidateEquipChipRecycleCompatibility());
                Step("ValidateDrawCompatibility", () => ValidateDrawCompatibility());
                Step("ValidateDrawRules", () => ValidateDrawRules());
                Step("ValidateDrawCanLiverActivityId", () => ValidateDrawCanLiverActivityId());
                Step("ValidateItemUseCompatibility", () => ValidateItemUseCompatibility());
                Step("ValidateItemBuyAssetCompatibility", () => ValidateItemBuyAssetCompatibility());
                Step("ValidateAutoUseGiftCompatibility", () => ValidateAutoUseGiftCompatibility());
                Step("ValidateItemRecycleBatchCompatibility", () => ValidateItemRecycleBatchCompatibility());
                Step("ValidateItemSellCompatibility", () => ValidateItemSellCompatibility());
                Step("ValidateInventoryMaxCountCompatibility", () => ValidateInventoryMaxCountCompatibility());
                Step("ValidateChatCompatibility", () => ValidateChatCompatibility());
                Step("ValidateCommandCompatibility", () => ValidateCommandCompatibility());
                Step("ValidateSceneCommandCompatibility", () => ValidateSceneCommandCompatibility());
                Step("ValidateMissingFeatureCompatibility", () => ValidateMissingFeatureCompatibility());
                Step("ValidateRetailQuickWins", () => ValidateRetailQuickWins());
                Step("ValidateFashionSuitRewardCompatibility", () => ValidateFashionSuitRewardCompatibility());
                Step("ValidateBiancaTheatreCompatibility", () => ValidateBiancaTheatreCompatibility());
                Step("ValidateTheatreCompatibility", () => ValidateTheatreCompatibility());
                Step("ValidateTheatre4Compatibility", () => ValidateTheatre4Compatibility());
                Step("ValidateTheatre5Compatibility", () => ValidateTheatre5Compatibility());
                Step("ValidateTheatre6Compatibility", () => ValidateTheatre6Compatibility());
                Step("ValidateCharacterTowerCompatibility", () => ValidateCharacterTowerCompatibility());
                Step("ValidateShopCompatibility", () => ValidateShopCompatibility());
                Step("ValidateShopRefreshCompatibility", () => ValidateShopRefreshCompatibility());
                Step("ValidateHonorLevelCompatibility", () => ValidateHonorLevelCompatibility());
                Step("ValidateAccountCommandCompatibility", () => ValidateAccountCommandCompatibility());
                Step("ValidatePurchasesCompatibility", () => ValidatePurchasesCompatibility());
                Step("ValidateCnFirstPayCompatibility", () => ValidateCnFirstPayCompatibility());
                Step("ValidateChatSocialCompatibility", () => ValidateChatSocialCompatibility());
                Step("ValidateEquipPartnerCompatibility", () => ValidateEquipPartnerCompatibility());
                Step("ValidateEquipCommand", () => ValidateEquipCommand());
                Step("ValidateCollectionMiscCompatibility", () => ValidateCollectionMiscCompatibility());
                Step("ValidateWardrobePhotoCompatibility", () => ValidateWardrobePhotoCompatibility());
                Step("ValidateMiscSystemCompatibility", () => ValidateMiscSystemCompatibility());
                Step("ValidateMiscPlayerCompatibility", () => ValidateMiscPlayerCompatibility());
                Step("ValidatePartialModesCompatibility", () => ValidatePartialModesCompatibility());
                Step("ValidateSmallRewardsCompatibility", () => ValidateSmallRewardsCompatibility());
                Step("ValidateFavorMemoryCompatibility", () => ValidateFavorMemoryCompatibility());
                Step("ValidateFriendsCompatibility", () => ValidateFriendsCompatibility());
                Step("ValidateWeeklyActivenessCompatibility", () => ValidateWeeklyActivenessCompatibility());
                Step("ValidateArchiveCompatibility", () => ValidateArchiveCompatibility());
                Step("ValidateWheelchairManualPurchaseCompatibility", () => ValidateWheelchairManualPurchaseCompatibility());
                Step("ValidateCurrentClientNoticeFixtures", () => ValidateCurrentClientNoticeFixtures());
                Step("ValidateCurrentClientNoticeEndpoints", () => ValidateCurrentClientNoticeEndpoints().GetAwaiter().GetResult());
                Step("ValidateLifeTreeFinishProcessRequestCompatibility", () => ValidateLifeTreeFinishProcessRequestCompatibility());
                Step("ValidateSteamClientConfig", () => ValidateSteamClientConfig());
                Step("RunAudioPlayerCompatibility", () => RunAudioPlayerCompatibility());
                Step("RunAudioPlayerUpgradeCompatibility", () => RunAudioPlayerUpgradeCompatibility());
                Step("ValidateVersion48Frames", () => ValidateVersion48Frames());
                Step("ValidateVersion48DrawCubCompatibility", () => ValidateVersion48DrawCubCompatibility());
                Step("ValidateDateALiveTaskProgressCompatibility", () => ValidateDateALiveTaskProgressCompatibility());
                Step("ValidateVersion48EquipmentCosmetics", () => ValidateVersion48EquipmentCosmetics());
                Step("ValidatePassportCompatibility", () => ValidatePassportCompatibility());
                Step("ValidateStageGeneralSkillBanCompatibility", () => ValidateStageGeneralSkillBanCompatibility());
                Step("ValidateTeamRecommendCompatibility", () => ValidateTeamRecommendCompatibility());
                Step("ValidateTeamRecommendGlobalStandings", () => ValidateTeamRecommendGlobalStandings());
                Step("ValidateEnvelopeCatchUpAndReissue", () => ValidateEnvelopeCatchUpAndReissue());
                Step("ValidateMissingCalendarAscNetPolicy", () => ValidateMissingCalendarAscNetPolicy());
                Step("ValidateVersion49EventAvailability", () => ValidateVersion49EventAvailability());
                Step("ValidateV70CoreCompatibility", () => ValidateV70CoreCompatibility());
                Step("ValidateBigWorldMainline", () => ValidateBigWorldMainline());
                Step("ValidateCommanderCompatibility", () => ValidateCommanderCompatibility());
                Step("ValidateRaceCompatibility", () => ValidateRaceCompatibility());
                Step("ValidateVersion49MemoryShop", () => ValidateVersion49MemoryShop());
                Step("ValidateBountyChallenge", () => ValidateBountyChallenge());
                Step("ValidateShopNames", () => ValidateShopNames());
                Step("ValidateRegionTextRequests", () => ValidateRegionTextRequests());
                Step("ValidateEquipmentOneClickShops", () => ValidateEquipmentOneClickShops());
                Step("ValidateEquipmentOneClickUpgrade", () => ValidateEquipmentOneClickUpgrade());
                Step("ValidateMemoryLoginAndBulkFeed", () => ValidateMemoryLoginAndBulkFeed());
                Step("ValidatePartnerQuickUpgrade", () => ValidatePartnerQuickUpgrade());
                Step("ValidateAnniversaryPreHeatingCompatibility", () => ValidateAnniversaryPreHeatingCompatibility());
                Step("ValidateCosmicDailyTasks", () => ValidateCosmicDailyTasks());
                Step("RunMineSweepingCompatibility", () => RunMineSweepingCompatibility());
                Step("ValidatePacMan2Compatibility", () => ValidatePacMan2Compatibility());
                Step("ValidateEventTasksCompatibility", () => ValidateEventTasksCompatibility());
                Step("ValidateReformCompatibility", () => ValidateReformCompatibility());
                Step("ValidateArenaForge", () => ValidateArenaForge());
                Step("ValidateMentorCompatibility", () => ValidateMentorCompatibility());
                Step("ValidateEquipmentSlotNotifications", () => ValidateEquipmentSlotNotifications());
                Step("RunFangKuaiCompatibility", () => RunFangKuaiCompatibility());
                Step("RunPunishaarCompatibility", () => RunPunishaarCompatibility());
                Step("ValidateTransfiniteTowerBoundary", () => ValidateTransfiniteTowerBoundary());
                Step("ValidateTransfiniteTowerRanking", () => ValidateTransfiniteTowerRanking());
                Step("ValidateTransfiniteTowerProgression", () => ValidateTransfiniteTowerProgression());
                Step("ValidateChatBoardRewardGrants", () => ValidateChatBoardRewardGrants());
                Step("ValidateVersion48MainLine43", () => ValidateVersion48MainLine43());
                Step("ValidateVersion48BossTrialWindows", () => ValidateVersion48BossTrialWindows());
                Step("ValidateRosterLife48Compatibility", () => ValidateRosterLife48Compatibility());
                Step("ValidateVersion48GuideCompletion", () => ValidateVersion48GuideCompletion());
                Step("ValidateVersion48EventPanelTasks", () => ValidateVersion48EventPanelTasks());
                Step("ValidateVersion48AffectionStoryTask", () => ValidateVersion48AffectionStoryTask());
                Step("ValidateFestivalExperimentClearRelogin", () => ValidateFestivalExperimentClearRelogin());
                Step("ValidateVersion48TeachingTreasureClaims", () => ValidateVersion48TeachingTreasureClaims());
                Step("ValidateCoatingGacha48Compatibility", () => ValidateCoatingGacha48Compatibility());
                Step("ValidateWeaponCoatingIdSpace", () => ValidateWeaponCoatingIdSpace());
                Step("ValidateCharacterCommandCompatibility", () => ValidateCharacterCommandCompatibility());
                Step("ValidateAccountCommandCompatibility", () => ValidateAccountCommandCompatibility());
                Step("ValidateHonorLevelCompatibility", () => ValidateHonorLevelCompatibility());
                Step("ValidateBackgroundRewardGrants", () => ValidateBackgroundRewardGrants());
                Step("ValidateGuildWarPopupActionCompatibility", () => ValidateGuildWarPopupActionCompatibility());
                Step("ValidateVersion47ConcertStartCompatibility", () => ValidateVersion47ConcertStartCompatibility());
                Step("ValidateKuroSdkCompatibilityEndpoints", () => ValidateKuroSdkCompatibilityEndpoints().GetAwaiter().GetResult());
                Step("ValidateAndroidSdkConfig", () => ValidateAndroidSdkConfig().GetAwaiter().GetResult());
                Step("ValidateCnSdkConfiguration", () => ValidateCnSdkConfiguration().GetAwaiter().GetResult());
                Step("ValidateCnSdkLogin", () => ValidateCnSdkLogin().GetAwaiter().GetResult());
                Step("ValidatePublicHostingHardening", () => ValidatePublicHostingHardening());
                Step("ValidateSdkAndCoreRpcCompatibility", () => ValidateSdkAndCoreRpcCompatibility());
                Step("ValidateRelogPersistenceCompatibility", () => ValidateRelogPersistenceCompatibility());
                Step("ValidateStructuralInvariants", () => ValidateStructuralInvariants());
                Step("ValidateLoginResilience", () => ValidateLoginResilience());
                if (keepGoingFailures > 0)
                    Environment.ExitCode = 1;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                Environment.ExitCode = 1;
            }
        }

        // `--keep-going` runs every full-sequence test, printing @@PASS/@@FAIL per test, instead of stopping at the
        // first failure; the process still exits non-zero if any test failed.
        private static bool keepGoing;
        private static int keepGoingFailures;

        private static void Step(string name, Action test)
        {
            if (!keepGoing)
            {
                test();
                return;
            }
            try
            {
                test();
                Console.WriteLine($"@@PASS {name}");
            }
            catch (Exception ex)
            {
                keepGoingFailures++;
                Exception inner = ex is System.Reflection.TargetInvocationException { InnerException: { } cause } ? cause : ex;
                Console.WriteLine($"@@FAIL {name} {inner.GetType().Name}: {inner.Message.Split('\n')[0]}");
            }
        }

        private static void ValidateWheelchairManualFullCompatibility()
        {
            ValidateWheelchairManualCompatibility();
            ValidateWheelchairManualPurchaseCompatibility();
            ValidateWheelchairManualBattlePassCompatibility();
            ValidateWheelchairManualLottoCompatibility();
            ValidateWheelchairManualNaturalTaskCompatibility();
            ValidateWheelchairManualGuideCompatibility();
            ValidateWheelchairManualGuildCompatibility();
        }

        private static void ValidateWeaponOverrunCompatibility()
        {
            const uint equipId = 1457;
            const uint harmonyTwoEquipId = 2291;
            EquipData equip = new()
            {
                Id = equipId,
                TemplateId = 2386001,
                Level = 45,
                WeaponOverrunData = new()
            };
            EquipData harmonyTwoEquip = new()
            {
                Id = harmonyTwoEquipId,
                TemplateId = 2526001,
                CharacterId = 1531005,
                Level = 45,
                WeaponOverrunData = new()
                {
                    Level = 1,
                    ActiveSuits = [1606],
                    ChoseSuit = 1606
                }
            };
            AscNet.Common.Database.Character character = new()
            {
                Uid = equipId,
                Characters = [],
                Equips = [equip, harmonyTwoEquip],
                Fashions = []
            };
            AscNet.Common.Database.Inventory inventory = new()
            {
                Uid = character.Uid,
                Items =
                [
                    new Item { Id = 34000, Count = 239, CreateTime = 1, RefreshTime = 1 },
                    new Item { Id = 34001, Count = 50, CreateTime = 1, RefreshTime = 1 },
                    new Item { Id = 47, Count = 18583, CreateTime = 1, RefreshTime = 1 }
                ]
            };

            using LoopbackSessionHarness harness = new(character, inventory: inventory);
            InvokeRequestHandler(
                harness,
                nameof(EquipWeaponOverrunLevelUpRequest),
                16_109,
                new EquipWeaponOverrunLevelUpRequest { EquipId = (int)equipId });
            AssertItemPush(
                harness.ReadPacket("EquipWeaponOverrunLevelUpRequest item push"),
                34000,
                214,
                "EquipWeaponOverrunLevelUpRequest item push");
            EquipWeaponOverrunLevelUpResponse levelResponse =
                ReadResponsePayload<EquipWeaponOverrunLevelUpResponse>(
                    harness.ReadPacket("EquipWeaponOverrunLevelUpResponse"),
                    nameof(EquipWeaponOverrunLevelUpResponse));
            AssertEqual(0, levelResponse.Code, "EquipWeaponOverrunLevelUpResponse code");
            AssertEqual(1, levelResponse.WeaponOverrunData.Level, "EquipWeaponOverrunLevelUpResponse level");
            AssertEqual(0, levelResponse.WeaponOverrunData.ActiveSuits.Count, "EquipWeaponOverrunLevelUpResponse active suits");
            AssertEqual(0, levelResponse.WeaponOverrunData.ChoseSuit, "EquipWeaponOverrunLevelUpResponse chosen suit");
            long[] expectedHarmonyMaterialCounts = [25, 20, 15, 10, 5, 0];
            for (int index = 0; index < expectedHarmonyMaterialCounts.Length; index++)
            {
                InvokeRequestHandler(
                    harness,
                    nameof(EquipWeaponOverrunLevelUpRequest),
                    16_110 + index,
                    new EquipWeaponOverrunLevelUpRequest { EquipId = (int)harmonyTwoEquipId });
                AssertItemPush(
                    harness.ReadPacket($"Harmony II level {index + 2} item push"),
                    34001,
                    expectedHarmonyMaterialCounts[index],
                    $"Harmony II level {index + 2} item push");
                EquipWeaponOverrunLevelUpResponse harmonyLevelResponse =
                    ReadResponsePayload<EquipWeaponOverrunLevelUpResponse>(
                        harness.ReadPacket($"Harmony II level {index + 2} response"),
                        nameof(EquipWeaponOverrunLevelUpResponse));
                AssertEqual(0, harmonyLevelResponse.Code, $"Harmony II level {index + 2} response code");
                AssertEqual(index + 2, harmonyLevelResponse.WeaponOverrunData.Level, $"Harmony II level {index + 2}");
                AssertIntegerList(
                    [1606],
                    harmonyLevelResponse.WeaponOverrunData.ActiveSuits.Select(id => (long)id).ToArray(),
                    $"Harmony II level {index + 2} active suits");
                AssertEqual(1606, harmonyLevelResponse.WeaponOverrunData.ChoseSuit, $"Harmony II level {index + 2} chosen suit");
            }

            InvokeRequestHandler(
                harness,
                nameof(EquipWeaponOverrunLevelUpRequest),
                16_116,
                new EquipWeaponOverrunLevelUpRequest { EquipId = (int)harmonyTwoEquipId });
            EquipWeaponOverrunLevelUpResponse maxHarmonyResponse =
                ReadResponsePayload<EquipWeaponOverrunLevelUpResponse>(
                    harness.ReadPacket("Harmony II max level response"),
                    nameof(EquipWeaponOverrunLevelUpResponse));
            AssertEqual(1, maxHarmonyResponse.Code, "Harmony II max level response code");
            AssertEqual(7, harmonyTwoEquip.WeaponOverrunData.Level, "Harmony II max level persisted state");

            InvokeRequestHandler(
                harness,
                nameof(EquipWeaponActiveOverrunSuitRequest),
                16_114,
                new EquipWeaponActiveOverrunSuitRequest { EquipId = (int)equipId, SuitId = 1606 });
            AssertItemPush(
                harness.ReadPacket("EquipWeaponActiveOverrunSuitRequest item push"),
                47,
                17383,
                "EquipWeaponActiveOverrunSuitRequest item push");
            EquipWeaponActiveOverrunSuitResponse activeResponse =
                ReadResponsePayload<EquipWeaponActiveOverrunSuitResponse>(
                    harness.ReadPacket("EquipWeaponActiveOverrunSuitResponse"),
                    nameof(EquipWeaponActiveOverrunSuitResponse));
            AssertEqual(0, activeResponse.Code, "EquipWeaponActiveOverrunSuitResponse code");
            AssertIntegerList([1606], activeResponse.WeaponOverrunData.ActiveSuits.Select(id => (long)id).ToArray(), "EquipWeaponActiveOverrunSuitResponse active suits");
            AssertEqual(0, activeResponse.WeaponOverrunData.ChoseSuit, "EquipWeaponActiveOverrunSuitResponse chosen suit");

            InvokeRequestHandler(
                harness,
                nameof(EquipWeaponChoseOverrunSuitRequest),
                16_115,
                new EquipWeaponChoseOverrunSuitRequest { EquipId = (int)equipId, SuitId = 1606 });
            EquipWeaponChoseOverrunSuitResponse choseResponse =
                ReadResponsePayload<EquipWeaponChoseOverrunSuitResponse>(
                    harness.ReadPacket("EquipWeaponChoseOverrunSuitResponse"),
                    nameof(EquipWeaponChoseOverrunSuitResponse));
            AssertEqual(0, choseResponse.Code, "EquipWeaponChoseOverrunSuitResponse code");
            AssertIntegerList([1606], choseResponse.WeaponOverrunData.ActiveSuits.Select(id => (long)id).ToArray(), "EquipWeaponChoseOverrunSuitResponse active suits");
            AssertEqual(1606, choseResponse.WeaponOverrunData.ChoseSuit, "EquipWeaponChoseOverrunSuitResponse chosen suit");
        }

        private static void InvokeRequestHandler<TRequest>(
            LoopbackSessionHarness harness,
            string requestName,
            int packetId,
            TRequest request)
        {
            GetRegisteredRequestHandler(requestName).Invoke(
                harness.Session,
                new Packet.Request
                {
                    Id = packetId,
                    Name = requestName,
                    Content = MessagePackSerializer.Serialize(request)
                });
        }

        private static TResponse ReadResponsePayload<TResponse>(Packet packet, string responseName)
        {
            AssertEqual(Packet.ContentType.Response, packet.Type, $"{responseName} packet type");
            Packet.Response response = MessagePackSerializer.Deserialize<Packet.Response>(packet.Content);
            AssertEqual(responseName, response.Name, $"{responseName} packet name");
            return MessagePackSerializer.Deserialize<TResponse>(response.Content);
        }

        private static NotifyItemDataList ReadItemPush(Packet packet, string name)
        {
            AssertEqual(Packet.ContentType.Push, packet.Type, $"{name} packet type");
            Packet.Push push = MessagePackSerializer.Deserialize<Packet.Push>(packet.Content);
            AssertEqual(nameof(NotifyItemDataList), push.Name, $"{name} packet name");
            return MessagePackSerializer.Deserialize<NotifyItemDataList>(push.Content);
        }

        private static void AssertItemPush(Packet packet, int itemId, long expectedCount, string name)
        {
            Item item = ReadItemPush(packet, name).ItemDataList.Single();
            AssertEqual(itemId, item.Id, $"{name} item id");
            AssertEqual(expectedCount, item.Count, $"{name} item count");
        }

        private static void ValidatePartnerSkillWearCompatibility()
        {
            List<PartnerSkillTable> skillRows = TableReaderV2.Parse<PartnerSkillTable>();
            Dictionary<int, PartnerPassiveSkillGroupTable> passiveGroups = TableReaderV2.Parse<PartnerPassiveSkillGroupTable>()
                .GroupBy(group => group.Id)
                .Where(group => group.Count() == 1)
                .ToDictionary(group => group.Key, group => group.Single());
            List<PartnerQualityTable> qualityRows = TableReaderV2.Parse<PartnerQualityTable>();
            Dictionary<int, PartnerMainSkillGroupTable> mainGroups = TableReaderV2.Parse<PartnerMainSkillGroupTable>()
                .GroupBy(group => group.Id)
                .Where(group => group.Count() == 1)
                .ToDictionary(group => group.Key, group => group.Single());

            (PartnerSkillTable Skill, PartnerQualityTable Quality, int[] PassiveIds) fixture = skillRows
                .SelectMany(skill => qualityRows
                    .Where(quality => quality.PartnerId == skill.PartnerId
                        && quality.SkillColumnCount >= 2
                        && skill.PassiveSkillGroupId.All(passiveGroups.ContainsKey))
                    .Select(quality => (
                        Skill: skill,
                        Quality: quality,
                        PassiveIds: skill.PassiveSkillGroupId.Select(groupId => passiveGroups[groupId].SkillId).ToArray())))
                .Where(value => value.PassiveIds.Distinct().Count() > value.Quality.SkillColumnCount)
                .OrderBy(value => value.Skill.PartnerId)
                .ThenBy(value => value.Quality.Quality)
                .FirstOrDefault();
            if (fixture.Skill is null)
                throw new InvalidDataException("Partner skill-wear compatibility: tables contain no partner with two passive slots and an overflow skill.");

            int capacity = fixture.Quality.SkillColumnCount;
            int[] passiveIds = fixture.PassiveIds.Distinct().ToArray();
            int[] mainGroupIds = fixture.Skill.MainSkillGroupId.Where(mainGroups.ContainsKey).Distinct().ToArray();
            int[] mainSkillIds = mainGroupIds.SelectMany(groupId => mainGroups[groupId].SkillId).Distinct().ToArray();
            if (mainSkillIds.Length < 2)
                throw new InvalidDataException("Partner skill-wear compatibility: fixture needs two table-backed main skills.");

            int packetId = 17_200;

            (LoopbackSessionHarness Harness, PartnerData Partner) CreateCase(string name, IEnumerable<int>? initiallyWorn = null)
            {
                HashSet<int> worn = initiallyWorn?.ToHashSet() ?? [];
                PartnerData partner = new()
                {
                    Id = 1,
                    TemplateId = fixture.Skill.PartnerId,
                    Quality = fixture.Quality.Quality,
                    UnlockSkillGroup = mainGroupIds.ToList(),
                    SkillList =
                    [
                        new PartnerSkillData { Id = mainSkillIds[0], Level = 1, IsWear = true, Type = 1 },
                        .. passiveIds.Select(id => new PartnerSkillData
                        {
                            Id = id,
                            Level = 1,
                            IsWear = worn.Contains(id),
                            Type = 2
                        })
                    ]
                };
                AscNet.Common.Database.Character character = new()
                {
                    Uid = 72_000 + packetId,
                    Characters = [],
                    Equips = [],
                    Fashions = [],
                    Partners = [partner]
                };
                return (new LoopbackSessionHarness(character, sessionId: $"partner-skill-wear-{name}"), partner);
            }

            void AssertNoExtraPacket(LoopbackSessionHarness harness, string name)
            {
                if (harness.TryReadAvailablePacket($"{name} unexpected packet", out Packet extra))
                    throw new InvalidDataException($"{name}: unexpected extra {extra.Type} packet.");
            }

            void AssertSuccess(
                string name,
                IEnumerable<int>? initiallyWorn,
                List<PartnerSkillWearInfo> entries,
                Action<PartnerData> assertState)
            {
                (LoopbackSessionHarness harness, PartnerData partner) = CreateCase(name, initiallyWorn);
                using (harness)
                {
                    int[] orderBefore = partner.SkillList.Select(skill => skill.Id).ToArray();
                    InvokeRequestHandler(harness, nameof(PartnerSkillWearRequest), packetId++,
                        new PartnerSkillWearRequest { PartnerId = partner.Id, SkillType = 2, SkillIdToWear = entries });
                    Packet pushPacket = harness.ReadPacket($"{name} NotifyPartnerDataList");
                    AssertEqual(Packet.ContentType.Push, pushPacket.Type, $"{name} first packet type");
                    Packet.Push push = MessagePackSerializer.Deserialize<Packet.Push>(pushPacket.Content);
                    AssertEqual(nameof(NotifyPartnerDataList), push.Name, $"{name} first packet name");
                    NotifyPartnerDataList payload = MessagePackSerializer.Deserialize<NotifyPartnerDataList>(push.Content);
                    AssertIntegerList([2], payload.OperateTypes.Select(Convert.ToInt64).ToArray(), $"{name} operation types");
                    AssertEqual(partner.Id, payload.PartnerDataList.Single().Id, $"{name} pushed partner");
                    AssertEqual(0, ReadResponsePayload<PartnerSkillWearResponse>(
                        harness.ReadPacket($"{name} PartnerSkillWearResponse"), nameof(PartnerSkillWearResponse)).Code,
                        $"{name} response code");
                    AssertIntegerList(orderBefore.Select(Convert.ToInt64).ToArray(),
                        partner.SkillList.Select(skill => (long)skill.Id).ToArray(), $"{name} skill list order");
                    assertState(partner);
                    AssertNoExtraPacket(harness, name);
                }
            }

            void AssertFailure(
                string name,
                int skillType,
                List<PartnerSkillWearInfo>? entries,
                IEnumerable<int>? initiallyWorn = null)
            {
                (LoopbackSessionHarness harness, PartnerData partner) = CreateCase(name, initiallyWorn);
                using (harness)
                {
                    (int Id, bool IsWear)[] before = partner.SkillList.Select(skill => (skill.Id, skill.IsWear)).ToArray();
                    InvokeRequestHandler(harness, nameof(PartnerSkillWearRequest), packetId++,
                        new PartnerSkillWearRequest { PartnerId = partner.Id, SkillType = skillType, SkillIdToWear = entries! });
                    AssertEqual(1, ReadResponsePayload<PartnerSkillWearResponse>(
                        harness.ReadPacket($"{name} PartnerSkillWearResponse"), nameof(PartnerSkillWearResponse)).Code,
                        $"{name} response code");
                    (int Id, bool IsWear)[] after = partner.SkillList.Select(skill => (skill.Id, skill.IsWear)).ToArray();
                    AssertEqual(string.Join(",", before), string.Join(",", after), $"{name} atomic partner state");
                    AssertNoExtraPacket(harness, name);
                }
            }

            AssertSuccess("reported two-passive wear", null,
                [
                    new PartnerSkillWearInfo { SkillId = passiveIds[0], IsWear = true },
                    new PartnerSkillWearInfo { SkillId = passiveIds[1], IsWear = true }
                ],
                partner =>
                {
                    AssertEqual(true, partner.SkillList.Single(skill => skill.Id == passiveIds[0]).IsWear,
                        "reported first passive state");
                    AssertEqual(true, partner.SkillList.Single(skill => skill.Id == passiveIds[1]).IsWear,
                        "reported second passive state");
                });
            AssertSuccess("single passive regression", null,
                [new PartnerSkillWearInfo { SkillId = passiveIds[0], IsWear = true }],
                partner => AssertEqual(true, partner.SkillList.Single(skill => skill.Id == passiveIds[0]).IsWear,
                    "single passive state"));

            int[] full = passiveIds.Take(capacity).ToArray();
            int replacement = passiveIds[capacity];
            AssertSuccess("full-capacity false-then-true swap", full,
                [
                    new PartnerSkillWearInfo { SkillId = full[0], IsWear = false },
                    new PartnerSkillWearInfo { SkillId = replacement, IsWear = true }
                ],
                partner =>
                {
                    AssertEqual(false, partner.SkillList.Single(skill => skill.Id == full[0]).IsWear,
                        "false-then-true removed state");
                    AssertEqual(true, partner.SkillList.Single(skill => skill.Id == replacement).IsWear,
                        "false-then-true replacement state");
                });
            AssertSuccess("full-capacity true-then-false swap", full,
                [
                    new PartnerSkillWearInfo { SkillId = replacement, IsWear = true },
                    new PartnerSkillWearInfo { SkillId = full[0], IsWear = false }
                ],
                partner =>
                {
                    AssertEqual(false, partner.SkillList.Single(skill => skill.Id == full[0]).IsWear,
                        "true-then-false removed state");
                    AssertEqual(true, partner.SkillList.Single(skill => skill.Id == replacement).IsWear,
                        "true-then-false replacement state");
                });

            AssertFailure("capacity overflow", 2,
                [new PartnerSkillWearInfo { SkillId = replacement, IsWear = true }], full);
            int unknownSkillId = passiveIds.Max() == int.MaxValue ? passiveIds.Min() - 1 : passiveIds.Max() + 1;
            AssertFailure("valid then unknown", 2,
                [
                    new PartnerSkillWearInfo { SkillId = passiveIds[0], IsWear = true },
                    new PartnerSkillWearInfo { SkillId = unknownSkillId, IsWear = true }
                ]);
            AssertSuccess("identical duplicate coalescing", null,
                [
                    new PartnerSkillWearInfo { SkillId = passiveIds[0], IsWear = true },
                    new PartnerSkillWearInfo { SkillId = passiveIds[0], IsWear = true }
                ],
                partner => AssertEqual(true, partner.SkillList.Single(skill => skill.Id == passiveIds[0]).IsWear,
                    "identical duplicate state"));
            AssertFailure("conflicting duplicate", 2,
                [
                    new PartnerSkillWearInfo { SkillId = passiveIds[0], IsWear = true },
                    new PartnerSkillWearInfo { SkillId = passiveIds[0], IsWear = false }
                ]);
            AssertFailure("null list", 2, null);
            AssertFailure("empty list", 2, []);
            AssertFailure("multi-main", 1,
                [
                    new PartnerSkillWearInfo { SkillId = mainSkillIds[0], IsWear = true },
                    new PartnerSkillWearInfo { SkillId = mainSkillIds[1], IsWear = true }
                ]);

            (LoopbackSessionHarness mainHarness, PartnerData mainPartner) = CreateCase("valid-main");
            using (mainHarness)
            {
                InvokeRequestHandler(mainHarness, nameof(PartnerSkillWearRequest), packetId++,
                    new PartnerSkillWearRequest
                    {
                        PartnerId = mainPartner.Id,
                        SkillType = 1,
                        SkillIdToWear = [new PartnerSkillWearInfo { SkillId = mainSkillIds[1], IsWear = true }]
                    });
                AssertPartnerUpdate(mainHarness.ReadPacket("valid main NotifyPartnerDataList"), mainPartner,
                    "valid main NotifyPartnerDataList");
                AssertEqual(0, ReadResponsePayload<PartnerSkillWearResponse>(
                    mainHarness.ReadPacket("valid main PartnerSkillWearResponse"), nameof(PartnerSkillWearResponse)).Code,
                    "valid main response code");
                AssertEqual(mainSkillIds[1], mainPartner.SkillList.Single(skill => skill.Type == 1).Id,
                    "valid main final skill");
                AssertNoExtraPacket(mainHarness, "valid main");
            }
        }

        private static void ValidatePartnerComposeCompatibility()
        {
            const int shardId = 201;
            AscNet.Common.Database.Character character = new()
            {
                Uid = 70_001,
                Characters = [],
                Equips = [],
                Fashions = [],
                Partners = []
            };
            AscNet.Common.Database.Inventory inventory = new()
            {
                Uid = character.Uid,
                Items = [new Item { Id = shardId, Count = 30 }]
            };

            using LoopbackSessionHarness harness = new(character, inventory: inventory, sessionId: "partner-compose-test");
            InvokeRequestHandler(
                harness,
                nameof(PartnerComposeRequest),
                17_001,
                new PartnerComposeRequest { TemplateIds = [16_010_000], IsOneKey = false });

            AssertItemPush(harness.ReadPacket("PartnerComposeRequest item push"), shardId, 0, "PartnerComposeRequest item push");
            Packet partnerPacket = harness.ReadPacket("NotifyPartnerDataList");
            AssertEqual(Packet.ContentType.Push, partnerPacket.Type, "NotifyPartnerDataList packet type");
            Packet.Push partnerPush = MessagePackSerializer.Deserialize<Packet.Push>(partnerPacket.Content);
            AssertEqual(nameof(NotifyPartnerDataList), partnerPush.Name, "NotifyPartnerDataList packet name");
            NotifyPartnerDataList partnerPayload = MessagePackSerializer.Deserialize<NotifyPartnerDataList>(partnerPush.Content);
            PartnerData partner = partnerPayload.PartnerDataList.Single();
            AssertEqual(16_010_000, partner.TemplateId, "composed partner template");
            AssertIntegerList([1], partnerPayload.OperateTypes.Select(value => (long)value).ToArray(), "partner add operation");
            AssertEqual(6, partner.SkillList.Count, "composed partner skills");
            PartnerSkillData activeSkill = partner.SkillList.Single(skill => skill.Type == 1);
            AssertEqual(1011, activeSkill.Id, "composed partner active skill id");
            AssertEqual(1, activeSkill.Level, "composed partner active skill level");
            AssertEqual(true, activeSkill.IsWear, "composed partner active skill wear state");
            AssertIntegerList(
                [50000, 50010, 50020, 50030, 50040],
                partner.SkillList.Where(skill => skill.Type == 2).Select(skill => (long)skill.Id).ToArray(),
                "composed partner passive skill ids");

            PartnerComposeResponse response = ReadResponsePayload<PartnerComposeResponse>(
                harness.ReadPacket("PartnerComposeResponse"),
                nameof(PartnerComposeResponse));
            AssertEqual(0, response.Code, "PartnerComposeResponse code");
            AssertEqual(1, character.Partners.Count, "persisted composed partner count");
            AssertEqual(0L, inventory.Items.Single(item => item.Id == shardId).Count, "composed shard balance");

            InvokeRequestHandler(
                harness,
                nameof(PartnerComposeRequest),
                17_002,
                new PartnerComposeRequest { TemplateIds = [16_010_000], IsOneKey = false });
            PartnerComposeResponse insufficientResponse = ReadResponsePayload<PartnerComposeResponse>(
                harness.ReadPacket("insufficient PartnerComposeResponse"),
                nameof(PartnerComposeResponse));
            AssertEqual(1, insufficientResponse.Code, "insufficient PartnerComposeResponse code");
            AssertEqual(1, character.Partners.Count, "insufficient compose partner count");

            AscNet.Common.Database.Character legacyCharacter = new()
            {
                Uid = 70_002,
                Characters = [],
                Equips = [],
                Fashions = [],
                Partners =
                [
                    new PartnerData
                    {
                        Id = 1,
                        TemplateId = 16_010_000,
                        SkillList =
                        [
                            new PartnerSkillData { Id = 50000, Level = 1, Type = 2 }
                        ]
                    }
                ]
            };
            AssertEqual(true, legacyCharacter.NormalizeCharactersForCurrentTables([]), "legacy partner normalization changed state");
            PartnerSkillData repairedActiveSkill = legacyCharacter.Partners.Single().SkillList.Single(skill => skill.Type == 1);
            AssertEqual(1011, repairedActiveSkill.Id, "legacy partner repaired active skill id");
            AssertEqual(1, repairedActiveSkill.Level, "legacy partner repaired active skill level");

            AscNet.Common.Database.Character carriedPartnerMigration = new()
            {
                Uid = 70_005,
                Characters =
                [
                    new CharacterData { Id = 1021001 },
                    new CharacterData { Id = 1021005 },
                    new CharacterData
                    {
                        Id = 1341002,
                        SkillList = [new CharacterSkill { Id = 134216, Level = 1 }]
                    }
                ],
                Equips = [],
                Fashions = [],
                Partners =
                [
                    new PartnerData
                    {
                        Id = 1,
                        TemplateId = 16_150_000,
                        CharacterId = 1021001,
                        SkillList = [new PartnerSkillData { Id = 1291, Level = 5, IsWear = true, Type = 1 }]
                    },
                    new PartnerData
                    {
                        Id = 2,
                        TemplateId = 16_150_000,
                        CharacterId = 1021005,
                        SkillList = [new PartnerSkillData { Id = 1291, Level = 3, IsWear = true, Type = 1 }]
                    },
                    new PartnerData { Id = 3, TemplateId = 16_090_000, CharacterId = 1021005 },
                    new PartnerData { Id = 4, TemplateId = 16_090_000, CharacterId = 1021001 }
                ]
            };
            AssertEqual(true, carriedPartnerMigration.NormalizeCharactersForCurrentTables([]),
                "persisted partner carry normalization changed state");
            AssertEqual(1021001, carriedPartnerMigration.Partners.Single(partner => partner.Id == 1).CharacterId,
                "non-recommended persisted Motorbolt retained");
            AssertEqual(1021005, carriedPartnerMigration.Partners.Single(partner => partner.Id == 2).CharacterId,
                "recommended persisted Motorbolt retained");
            AssertEqual(1292,
                carriedPartnerMigration.Partners.Single(partner => partner.Id == 1)
                    .SkillList.Single(skill => skill.Type == 1).Id,
                "persisted carried main skill remapped to non-recommended character element");
            AssertEqual(5,
                carriedPartnerMigration.Partners.Single(partner => partner.Id == 1)
                    .SkillList.Single(skill => skill.Type == 1).Level,
                "persisted carried main skill level preserved");
            AssertEqual(1294,
                carriedPartnerMigration.Partners.Single(partner => partner.Id == 2)
                    .SkillList.Single(skill => skill.Type == 1).Id,
                "persisted carried main skill remapped to recommended character element");
            AssertEqual(0, carriedPartnerMigration.Partners.Single(partner => partner.Id == 3).CharacterId,
                "duplicate persisted carrier unequipped");
            AssertEqual(0, carriedPartnerMigration.Partners.Single(partner => partner.Id == 4).CharacterId,
                "second duplicate persisted carrier unequipped without recommendation preference");
            CharacterData normalizedJetavie = carriedPartnerMigration.Characters.Single(character => character.Id == 1341002);
            AssertEqual(false, normalizedJetavie.SkillList.Any(skill => skill.Id == 134216),
                "unconfigured persisted character skill removed");
            AssertEqual(true, normalizedJetavie.SkillList.Any(skill => skill.Id == 132216),
                "configured character skill restored");

            AscNet.Common.Database.Character highIndexCharacter = new()
            {
                Uid = 70_004,
                Characters = [],
                Equips = [],
                Fashions = [],
                Partners = []
            };
            AscNet.Common.Database.Inventory highIndexInventory = new()
            {
                Uid = highIndexCharacter.Uid,
                Items = [new Item { Id = 239, Count = 30 }]
            };
            using (LoopbackSessionHarness highIndexHarness = new(
                highIndexCharacter,
                inventory: highIndexInventory,
                sessionId: "partner-high-index-compose-test"))
            {
                InvokeRequestHandler(
                    highIndexHarness,
                    nameof(PartnerComposeRequest),
                    17_003,
                    new PartnerComposeRequest { TemplateIds = [239], IsOneKey = false });
                AssertItemPush(
                    highIndexHarness.ReadPacket("high-index PartnerComposeRequest item push"),
                    239,
                    0,
                    "high-index PartnerComposeRequest item push");
                Packet highIndexPartnerPacket = highIndexHarness.ReadPacket("high-index NotifyPartnerDataList");
                Packet.Push highIndexPartnerPush = MessagePackSerializer.Deserialize<Packet.Push>(highIndexPartnerPacket.Content);
                NotifyPartnerDataList highIndexPartnerPayload =
                    MessagePackSerializer.Deserialize<NotifyPartnerDataList>(highIndexPartnerPush.Content);
                AssertEqual(16_390_000, highIndexPartnerPayload.PartnerDataList.Single().TemplateId, "high-index composed partner template");
                AssertEqual(0, ReadResponsePayload<PartnerComposeResponse>(
                    highIndexHarness.ReadPacket("high-index PartnerComposeResponse"),
                    nameof(PartnerComposeResponse)).Code, "high-index PartnerComposeResponse code");
            }
            PartnerTable grandDukeConfig = TableReaderV2.Parse<PartnerTable>()
                .Single(partner => partner.Id == 16_400_000);
            PartnerSkillTable grandDukeSkillConfig = TableReaderV2.Parse<PartnerSkillTable>()
                .Single(skill => skill.PartnerId == grandDukeConfig.Id);
            PartnerMainSkillGroupTable grandDukeMainSkillGroup = TableReaderV2.Parse<PartnerMainSkillGroupTable>()
                .Single(group => group.Id == grandDukeSkillConfig.DefaultMainSkillGroupId);
            ILookup<int, PartnerPassiveSkillGroupTable> grandDukePassiveSkillGroups =
                TableReaderV2.Parse<PartnerPassiveSkillGroupTable>().ToLookup(group => group.Id);
            ItemTable grandDukeShard = TableReaderV2.Parse<ItemTable>()
                .Single(item => item.Id == grandDukeConfig.ChipItemId);
            AssertEqual(8, grandDukeShard.ItemType, "Grand Duke shard item type");

            const long grandDukeUid = -16_400_001;
            FilterDefinition<AscNet.Common.Database.Character> grandDukeCharacterFilter =
                Builders<AscNet.Common.Database.Character>.Filter.Eq(character => character.Uid, grandDukeUid);
            FilterDefinition<AscNet.Common.Database.Inventory> grandDukeInventoryFilter =
                Builders<AscNet.Common.Database.Inventory>.Filter.Eq(inventory => inventory.Uid, grandDukeUid);
            AscNet.Common.Database.Character.collection.DeleteMany(grandDukeCharacterFilter);
            AscNet.Common.Database.Inventory.collection.DeleteMany(grandDukeInventoryFilter);
            AscNet.Common.Database.Character grandDukeCharacter = new()
            {
                Id = ObjectId.GenerateNewId(),
                Uid = grandDukeUid,
                Characters = [],
                Equips = [],
                Fashions = [],
                Partners = []
            };
            AscNet.Common.Database.Inventory grandDukeInventory = new()
            {
                Id = ObjectId.GenerateNewId(),
                Uid = grandDukeUid,
                Items = [new Item { Id = grandDukeConfig.ChipItemId, Count = grandDukeConfig.ChipNeedCount }]
            };
            AscNet.Common.Database.Character.collection.InsertOne(grandDukeCharacter);
            AscNet.Common.Database.Inventory.collection.InsertOne(grandDukeInventory);
            try
            {
                using LoopbackSessionHarness grandDukeHarness = new(
                    grandDukeCharacter,
                    inventory: grandDukeInventory,
                    sessionId: "partner-grand-duke-compose-test");
                InvokeRequestHandler(
                    grandDukeHarness,
                    nameof(PartnerComposeRequest),
                    17_004,
                    new PartnerComposeRequest { TemplateIds = [grandDukeConfig.ChipItemId], IsOneKey = false });
                AssertItemPush(
                    grandDukeHarness.ReadPacket("Grand Duke PartnerComposeRequest item push"),
                    grandDukeConfig.ChipItemId,
                    0,
                    "Grand Duke PartnerComposeRequest item push");
                Packet grandDukePartnerPacket = grandDukeHarness.ReadPacket("Grand Duke NotifyPartnerDataList");
                Packet.Push grandDukePartnerPush = MessagePackSerializer.Deserialize<Packet.Push>(grandDukePartnerPacket.Content);
                NotifyPartnerDataList grandDukePartnerPayload =
                    MessagePackSerializer.Deserialize<NotifyPartnerDataList>(grandDukePartnerPush.Content);
                PartnerData grandDukePartner = grandDukePartnerPayload.PartnerDataList.Single();
                AssertEqual(grandDukeConfig.Id, grandDukePartner.TemplateId, "Grand Duke composed partner template");
                AssertEqual(grandDukeConfig.InitQuality, grandDukePartner.Quality, "Grand Duke composed partner quality");
                AssertIntegerList([1], grandDukePartnerPayload.OperateTypes.Select(value => (long)value).ToArray(),
                    "Grand Duke partner add operation");
                long[] grandDukeExpectedSkillIds = grandDukeSkillConfig.PassiveSkillGroupId
                    .Select(groupId => grandDukePassiveSkillGroups[groupId].Single().SkillId)
                    .Prepend(grandDukeMainSkillGroup.SkillId.First())
                    .Select(Convert.ToInt64)
                    .ToArray();
                AssertIntegerList(
                    grandDukeExpectedSkillIds,
                    grandDukePartner.SkillList.Select(skill => (long)skill.Id).ToArray(),
                    "Grand Duke composed partner skills");
                PartnerSkillData grandDukeActiveSkill = grandDukePartner.SkillList.Single(skill => skill.Type == 1);
                AssertEqual(1, grandDukeActiveSkill.Level, "Grand Duke active skill level");
                AssertEqual(true, grandDukeActiveSkill.IsWear, "Grand Duke active skill wear state");
                AssertEqual(5, grandDukePartner.SkillList.Count(skill => skill.Type == 2), "Grand Duke passive skill count");
                AssertEqual(true, grandDukePartner.SkillList.Where(skill => skill.Type == 2)
                    .All(skill => skill.Level == 1 && !skill.IsWear), "Grand Duke passive skill initial state");
                AssertEqual(0, ReadResponsePayload<PartnerComposeResponse>(
                    grandDukeHarness.ReadPacket("Grand Duke PartnerComposeResponse"),
                    nameof(PartnerComposeResponse)).Code, "Grand Duke PartnerComposeResponse code");

                AscNet.Common.Database.Character persistedGrandDuke =
                    AscNet.Common.Database.Character.FromUid(grandDukeUid, grandDukeHarness.Session.player.GatherRewards);
                AscNet.Common.Database.Inventory persistedGrandDukeInventory =
                    AscNet.Common.Database.Inventory.FromUid(grandDukeUid);
                AssertEqual(grandDukeConfig.Id, persistedGrandDuke.Partners.Single().TemplateId,
                    "persisted Grand Duke partner template");
                AssertIntegerList(
                    grandDukePartner.SkillList.Select(skill => (long)skill.Id).ToArray(),
                    persistedGrandDuke.Partners.Single().SkillList.Select(skill => (long)skill.Id).ToArray(),
                    "persisted Grand Duke partner skills");
                AssertEqual(0L, persistedGrandDukeInventory.Items.Single(item => item.Id == grandDukeConfig.ChipItemId).Count,
                    "persisted Grand Duke shard balance");

                InvokeRequestHandler(
                    grandDukeHarness,
                    nameof(PartnerComposeRequest),
                    17_005,
                    new PartnerComposeRequest { TemplateIds = [int.MaxValue], IsOneKey = false });
                AssertEqual(1, ReadResponsePayload<PartnerComposeResponse>(
                    grandDukeHarness.ReadPacket("invalid Grand Duke PartnerComposeResponse"),
                    nameof(PartnerComposeResponse)).Code, "invalid compose selector code");
                AssertEqual(1, grandDukeCharacter.Partners.Count, "invalid compose selector partner count");
                AssertEqual(0L, grandDukeInventory.Items.Single(item => item.Id == grandDukeConfig.ChipItemId).Count,
                    "invalid compose selector shard balance");
                if (grandDukeHarness.TryReadAvailablePacket("invalid Grand Duke unexpected packet", out Packet extra))
                    throw new InvalidDataException($"invalid Grand Duke selector emitted unexpected {extra.Type} packet.");
            }
            finally
            {
                AscNet.Common.Database.Character.collection.DeleteMany(grandDukeCharacterFilter);
                AscNet.Common.Database.Inventory.collection.DeleteMany(grandDukeInventoryFilter);
            }

            ValidatePartnerProgressionCompatibility();
        }

        private static void ValidatePartnerProgressionCompatibility()
        {
            PartnerData partner = new()
            {
                Id = 44,
                TemplateId = 16_090_000,
                CharacterId = 1041005,
                Level = 1,
                Quality = 2,
                SkillList =
                [
                    new PartnerSkillData { Id = 1185, Level = 1, IsWear = true, Type = 1 },
                    new PartnerSkillData { Id = 58000, Level = 1, Type = 2 },
                    new PartnerSkillData { Id = 58010, Level = 1, Type = 2 },
                    new PartnerSkillData { Id = 58020, Level = 1, Type = 2 },
                    new PartnerSkillData { Id = 58030, Level = 1, Type = 2 },
                    new PartnerSkillData { Id = 58040, Level = 1, Type = 2 }
                ],
                UnlockSkillGroup = [117, 118]
            };
            PartnerData duplicatePartner = new()
            {
                Id = 45,
                TemplateId = partner.TemplateId,
                Quality = partner.Quality,
                SkillList = [],
                UnlockSkillGroup = []
            };
            AscNet.Common.Database.Character character = new()
            {
                Characters = [new CharacterData { Id = 1021001 }, new CharacterData { Id = 1021005 }, new CharacterData { Id = 1041005 }],
                Equips = [],
                Fashions = [],
                Partners = [partner, duplicatePartner]
            };
            AscNet.Common.Database.Inventory inventory = new()
            {
                Uid = character.Uid,
                Items =
                [
                    new Item { Id = AscNet.Common.Database.Inventory.Coin, Count = 100_000 },
                    new Item { Id = 30113, Count = 1 },
                    new Item { Id = 40200, Count = 36 },
                    new Item { Id = 40201, Count = 12 },
                    new Item { Id = 40301, Count = 60 },
                    new Item { Id = 30114, Count = 1 },
                ]
            };

            using MongoCollectionOverride mongoOverride =
                MongoCollectionOverride.InstallForDailySignInCompatibility(
                    out _,
                    out RecordingMongoCollectionProxy<AscNet.Common.Database.Character> characterCollection,
                    out _);
            using LoopbackSessionHarness harness = new(character, inventory: inventory, sessionId: "partner-progression-test");
            void AssertNoExtraPacket(string name)
            {
                if (harness.TryReadAvailablePacket($"{name} unexpected packet", out Packet extra))
                    throw new InvalidDataException($"{name}: unexpected extra {extra.Type} packet.");
            }

            InvokeRequestHandler(harness, nameof(PartnerUpdateLockRequest), 17_096,
                new PartnerUpdateLockRequest { PartnerId = partner.Id, IsLock = true });
            AssertEqual(0, ReadResponsePayload<PartnerUpdateLockResponse>(
                harness.ReadPacket("lock PartnerUpdateLockResponse"), nameof(PartnerUpdateLockResponse)).Code,
                "lock PartnerUpdateLockResponse code");
            AssertEqual(true, partner.IsLock, "partner lock state");
            AssertNoExtraPacket("partner lock response-only contract");

            InvokeRequestHandler(harness, nameof(PartnerUpdateLockRequest), 17_097,
                new PartnerUpdateLockRequest { PartnerId = partner.Id, IsLock = false });
            AssertEqual(0, ReadResponsePayload<PartnerUpdateLockResponse>(
                harness.ReadPacket("unlock PartnerUpdateLockResponse"), nameof(PartnerUpdateLockResponse)).Code,
                "unlock PartnerUpdateLockResponse code");
            AssertEqual(false, partner.IsLock, "partner unlock state");
            AssertNoExtraPacket("partner unlock response-only contract");

            InvokeRequestHandler(harness, nameof(PartnerUpdateLockRequest), 17_098,
                new PartnerUpdateLockRequest { PartnerId = int.MaxValue, IsLock = true });
            AssertEqual(1, ReadResponsePayload<PartnerUpdateLockResponse>(
                harness.ReadPacket("missing PartnerUpdateLockResponse"), nameof(PartnerUpdateLockResponse)).Code,
                "missing PartnerUpdateLockResponse code");
            AssertEqual(false, partner.IsLock, "missing partner lock preserves state");
            AssertNoExtraPacket("missing partner lock response-only contract");

            InvokeRequestHandler(
                harness,
                nameof(PartnerLevelUpRequest),
                17_100,
                new PartnerLevelUpRequest { PartnerId = partner.Id, UseItems = new() { [30114] = 1 } });
            PartnerLevelUpResponse rejectedMaterialResponse = ReadResponsePayload<PartnerLevelUpResponse>(
                harness.ReadPacket("invalid-material PartnerLevelUpResponse"),
                nameof(PartnerLevelUpResponse));
            AssertEqual(1, rejectedMaterialResponse.Code, "invalid-material PartnerLevelUpResponse code");
            AssertEqual(1, partner.Level, "invalid-material partner level");
            AssertEqual(1L, inventory.Items.Single(item => item.Id == 30114).Count, "invalid-material balance");

            InvokeRequestHandler(
                harness,
                nameof(PartnerLevelUpRequest),
                17_101,
                new PartnerLevelUpRequest { PartnerId = partner.Id, UseItems = new() { [30113] = 1 } });
            NotifyItemDataList levelItems = ReadItemPush(harness.ReadPacket("PartnerLevelUpRequest item push"), "PartnerLevelUpRequest item push");
            AssertEqual(95_000L, levelItems.ItemDataList.Single(item => item.Id == AscNet.Common.Database.Inventory.Coin).Count, "partner level-up coin balance");
            AssertEqual(0L, levelItems.ItemDataList.Single(item => item.Id == 30113).Count, "partner level-up material balance");
            PartnerLevelUpResponse levelResponse = ReadResponsePayload<PartnerLevelUpResponse>(
                harness.ReadPacket("PartnerLevelUpResponse"),
                nameof(PartnerLevelUpResponse));
            AssertEqual(0, levelResponse.Code, "PartnerLevelUpResponse code");
            AssertEqual(10, levelResponse.Level, "PartnerLevelUpResponse level");
            AssertEqual(0, levelResponse.Exp, "PartnerLevelUpResponse exp");

            InvokeRequestHandler(harness, nameof(PartnerBreakThroughRequest), 17_102,
                new PartnerBreakThroughRequest { PartnerId = partner.Id });
            NotifyItemDataList breakthroughItems = ReadItemPush(
                harness.ReadPacket("PartnerBreakThroughRequest item push"), "PartnerBreakThroughRequest item push");
            AssertEqual(85_000L, breakthroughItems.ItemDataList.Single(item => item.Id == AscNet.Common.Database.Inventory.Coin).Count, "partner breakthrough coin balance");
            AssertEqual(0L, breakthroughItems.ItemDataList.Single(item => item.Id == 40200).Count, "partner breakthrough first material");
            AssertEqual(0L, breakthroughItems.ItemDataList.Single(item => item.Id == 40201).Count, "partner breakthrough second material");
            PartnerBreakThroughResponse breakthroughResponse = ReadResponsePayload<PartnerBreakThroughResponse>(
                harness.ReadPacket("PartnerBreakThroughResponse"), nameof(PartnerBreakThroughResponse));
            AssertEqual(0, breakthroughResponse.Code, "PartnerBreakThroughResponse code");
            AssertEqual(1, breakthroughResponse.BreakTimes, "PartnerBreakThroughResponse break times");
            AssertEqual(1, partner.Level, "partner breakthrough reset level");
            AssertEqual(0, partner.Exp, "partner breakthrough reset exp");

            InvokeRequestHandler(harness, nameof(PartnerSkillUpRequest), 17_103,
                new PartnerSkillUpRequest { PartnerId = partner.Id, SkillId = 58000, Times = 1 });
            NotifyItemDataList skillItems = ReadItemPush(
                harness.ReadPacket("PartnerSkillUpRequest item push"), "PartnerSkillUpRequest item push");
            AssertEqual(65_000L, skillItems.ItemDataList.Single(item => item.Id == AscNet.Common.Database.Inventory.Coin).Count, "partner skill-up coin balance");
            AssertEqual(0L, skillItems.ItemDataList.Single(item => item.Id == 40301).Count, "partner skill-up material balance");
            AssertPartnerUpdate(harness.ReadPacket("PartnerSkillUpRequest partner push"), partner, "PartnerSkillUpRequest partner push");
            PartnerSkillUpResponse skillResponse = ReadResponsePayload<PartnerSkillUpResponse>(
                harness.ReadPacket("PartnerSkillUpResponse"), nameof(PartnerSkillUpResponse));
            PartnerSkillUpInfo skillUp = skillResponse.SkillUpInfo.Single();
            AssertEqual(0, skillResponse.Code, "PartnerSkillUpResponse code");
            AssertEqual(58000, skillUp.SkillId, "PartnerSkillUpResponse skill id");
            AssertEqual(1, skillUp.OriginLevel, "PartnerSkillUpResponse origin level");
            AssertEqual(2, skillUp.CurrentLevel, "PartnerSkillUpResponse current level");

            InvokeRequestHandler(harness, nameof(PartnerSkillWearRequest), 17_104,
                new PartnerSkillWearRequest
                {
                    PartnerId = partner.Id,
                    SkillType = 1,
                    SkillIdToWear = [new PartnerSkillWearInfo { IsWear = true, SkillId = 1181 }]
                });
            AssertPartnerUpdate(harness.ReadPacket("main PartnerSkillWearRequest partner push"), partner, "main PartnerSkillWearRequest partner push");
            AssertEqual(0, ReadResponsePayload<PartnerSkillWearResponse>(
                harness.ReadPacket("main PartnerSkillWearResponse"), nameof(PartnerSkillWearResponse)).Code,
                "main PartnerSkillWearResponse code");
            AssertEqual(1181, partner.SkillList.Single(skill => skill.Type == 1).Id, "worn main skill id");

            InvokeRequestHandler(harness, nameof(PartnerSkillWearRequest), 17_105,
                new PartnerSkillWearRequest
                {
                    PartnerId = partner.Id,
                    SkillType = 2,
                    SkillIdToWear = [new PartnerSkillWearInfo { IsWear = true, SkillId = 58010 }]
                });
            AssertPartnerUpdate(harness.ReadPacket("passive PartnerSkillWearRequest partner push"), partner, "passive PartnerSkillWearRequest partner push");
            AssertEqual(0, ReadResponsePayload<PartnerSkillWearResponse>(
                harness.ReadPacket("passive PartnerSkillWearResponse"), nameof(PartnerSkillWearResponse)).Code,
                "passive PartnerSkillWearResponse code");
            AssertEqual(true, partner.SkillList.Single(skill => skill.Id == 58010).IsWear, "worn passive skill state");

            InvokeRequestHandler(harness, nameof(PartnerSkillUpRequest), 17_106,
                new PartnerSkillUpRequest { PartnerId = partner.Id, SkillId = 58000, Times = 10 });
            PartnerSkillUpResponse cappedResponse = ReadResponsePayload<PartnerSkillUpResponse>(
                harness.ReadPacket("capped PartnerSkillUpResponse"), nameof(PartnerSkillUpResponse));
            AssertEqual(1, cappedResponse.Code, "capped PartnerSkillUpResponse code");
            AssertEqual(2, partner.SkillList.Single(skill => skill.Id == 58000).Level, "capped skill level");
            InvokeRequestHandler(harness, nameof(PartnerEvolutionRequest), 17_107,
                new PartnerEvolutionRequest { PartnerId = partner.Id });
            AssertEqual(1, ReadResponsePayload<PartnerEvolutionResponse>(
                harness.ReadPacket("incomplete-star PartnerEvolutionResponse"),
                nameof(PartnerEvolutionResponse)).Code,
                "incomplete-star PartnerEvolutionResponse code");
            AssertEqual(2, partner.Quality, "incomplete-star partner quality");
            AssertEqual(65_000L, inventory.Items.Single(item => item.Id == AscNet.Common.Database.Inventory.Coin).Count,
                "incomplete-star evolution coin balance");

            InvokeRequestHandler(harness, nameof(PartnerStarActivateRequest), 17_107,
                new PartnerStarActivateRequest { PartnerId = partner.Id, UsePartnerIdList = [duplicatePartner.Id] });
            Packet starPartnerPacket = harness.ReadPacket("PartnerStarActivateRequest partner push");
            Packet.Push starPartnerPush = MessagePackSerializer.Deserialize<Packet.Push>(starPartnerPacket.Content);
            AssertEqual(nameof(NotifyPartnerDataList), starPartnerPush.Name, "PartnerStarActivateRequest partner push name");
            NotifyPartnerDataList starPartnerPayload =
                MessagePackSerializer.Deserialize<NotifyPartnerDataList>(starPartnerPush.Content);
            AssertIntegerList([45, 44], starPartnerPayload.PartnerDataList.Select(value => (long)value.Id).ToArray(),
                "PartnerStarActivateRequest partner ids");
            AssertIntegerList([3, 2], starPartnerPayload.OperateTypes.Select(value => (long)value).ToArray(),
                "PartnerStarActivateRequest operation types");
            AssertEqual(0, ReadResponsePayload<PartnerStarActivateResponse>(
                harness.ReadPacket("PartnerStarActivateResponse"),
                nameof(PartnerStarActivateResponse)).Code,
                "PartnerStarActivateResponse code");
            AssertEqual(30, partner.StarSchedule, "activated partner star schedule");
            AssertEqual(1, character.Partners.Count, "consumed duplicate partner count");

            InvokeRequestHandler(harness, nameof(PartnerStarActivateRequest), 17_108,
                new PartnerStarActivateRequest { PartnerId = partner.Id });
            AssertEqual(1, ReadResponsePayload<PartnerStarActivateResponse>(
                harness.ReadPacket("missing-material PartnerStarActivateResponse"),
                nameof(PartnerStarActivateResponse)).Code,
                "missing-material PartnerStarActivateResponse code");
            AssertEqual(30, partner.StarSchedule, "missing-material partner star schedule");
            InvokeRequestHandler(harness, nameof(PartnerEvolutionRequest), 17_110,
                new PartnerEvolutionRequest { PartnerId = partner.Id });
            AssertItemPush(
                harness.ReadPacket("PartnerEvolutionRequest item push"),
                AscNet.Common.Database.Inventory.Coin,
                55_000,
                "PartnerEvolutionRequest item push");
            AssertPartnerUpdate(
                harness.ReadPacket("PartnerEvolutionRequest partner push"),
                partner,
                "PartnerEvolutionRequest partner push");
            AssertEqual(0, ReadResponsePayload<PartnerEvolutionResponse>(
                harness.ReadPacket("PartnerEvolutionResponse"),
                nameof(PartnerEvolutionResponse)).Code,
                "PartnerEvolutionResponse code");
            AssertEqual(3, partner.Quality, "evolved partner quality");
            AssertEqual(30, partner.StarSchedule, "evolved partner cumulative star schedule");
            PartnerData secondMaterial = new()
            {
                Id = 46,
                TemplateId = partner.TemplateId,
                Quality = partner.Quality,
                SkillList = [],
                UnlockSkillGroup = []
            };
            PartnerData thirdMaterial = new()
            {
                Id = 47,
                TemplateId = partner.TemplateId,
                Quality = partner.Quality,
                SkillList = [],
                UnlockSkillGroup = []
            };
            character.Partners.AddRange([secondMaterial, thirdMaterial]);
            InvokeRequestHandler(harness, nameof(PartnerStarActivateRequest), 17_111,
                new PartnerStarActivateRequest
                {
                    PartnerId = partner.Id,
                    UsePartnerIdList = [secondMaterial.Id, thirdMaterial.Id]
                });
            Packet multiPartnerPacket = harness.ReadPacket("multi-material PartnerStarActivateRequest partner push");
            Packet.Push multiPartnerPush = MessagePackSerializer.Deserialize<Packet.Push>(multiPartnerPacket.Content);
            NotifyPartnerDataList multiPartnerPayload =
                MessagePackSerializer.Deserialize<NotifyPartnerDataList>(multiPartnerPush.Content);
            AssertEqual(nameof(NotifyPartnerDataList), multiPartnerPush.Name,
                "multi-material PartnerStarActivateRequest push name");
            AssertIntegerList([46, 47, 44],
                multiPartnerPayload.PartnerDataList.Select(value => (long)value.Id).ToArray(),
                "multi-material PartnerStarActivateRequest partner ids");
            AssertIntegerList([3, 3, 2],
                multiPartnerPayload.OperateTypes.Select(value => (long)value).ToArray(),
                "multi-material PartnerStarActivateRequest operation types");
            AssertEqual(0, ReadResponsePayload<PartnerStarActivateResponse>(
                harness.ReadPacket("multi-material PartnerStarActivateResponse"),
                nameof(PartnerStarActivateResponse)).Code,
                "multi-material PartnerStarActivateResponse code");
            AssertEqual(90, partner.StarSchedule, "multi-material cumulative star schedule");
            AssertEqual(1, character.Partners.Count, "multi-material consumed partner count");
            PartnerData previouslyCarried = new()
            {
                Id = 48,
                TemplateId = 16_150_000,
                CharacterId = 1021005,
                SkillList = [new PartnerSkillData { Id = 1304, Level = 5, IsWear = true, Type = 1 }],
                UnlockSkillGroup = []
            };
            character.Partners.Add(previouslyCarried);
            InvokeRequestHandler(harness, nameof(PartnerCarryRequest), 17_112,
                new PartnerCarryRequest { PartnerId = partner.Id, CharacterId = 1021005 });
            Packet carryPacket = harness.ReadPacket("PartnerCarryRequest partner push");
            Packet.Push carryPush = MessagePackSerializer.Deserialize<Packet.Push>(carryPacket.Content);
            NotifyPartnerDataList carryPayload =
                MessagePackSerializer.Deserialize<NotifyPartnerDataList>(carryPush.Content);
            AssertEqual(nameof(NotifyPartnerDataList), carryPush.Name, "PartnerCarryRequest push name");
            AssertIntegerList([48, 44],
                carryPayload.PartnerDataList.Select(value => (long)value.Id).ToArray(),
                "PartnerCarryRequest partner ids");
            AssertIntegerList([2, 3],
                carryPayload.OperateTypes.Select(value => (long)value).ToArray(),
                "PartnerCarryRequest operation types");
            AssertEqual(0, ReadResponsePayload<PartnerCarryResponse>(
                harness.ReadPacket("PartnerCarryResponse"),
                nameof(PartnerCarryResponse)).Code,
                "PartnerCarryResponse code");
            AssertEqual(1041005, previouslyCarried.CharacterId, "displaced partner inherits selected previous character");
            AssertEqual(1021005, partner.CharacterId, "carried partner character id");
            AssertEqual(1305, previouslyCarried.SkillList.Single(skill => skill.Type == 1).Id,
                "displaced partner preserves group and follows inherited character element");
            AssertEqual(1184, partner.SkillList.Single(skill => skill.Type == 1).Id,
                "selected partner preserves group and follows target character element");

            PartnerData motorbolt = new()
            {
                Id = 49,
                SkillList = [new PartnerSkillData { Id = 1291, Level = 1, IsWear = true, Type = 1 }],
                TemplateId = 16_150_000,
                UnlockSkillGroup = []
            };
            character.Partners.Add(motorbolt);
            InvokeRequestHandler(harness, nameof(PartnerCarryRequest), 17_113,
                new PartnerCarryRequest { PartnerId = motorbolt.Id, CharacterId = 1041005 });
            NotifyPartnerDataList nonRecommendedPayload = MessagePackSerializer.Deserialize<NotifyPartnerDataList>(
                MessagePackSerializer.Deserialize<Packet.Push>(
                    harness.ReadPacket("non-recommended Motorbolt partner push").Content).Content);
            AssertIntegerList([48, 49],
                nonRecommendedPayload.PartnerDataList.Select(value => (long)value.Id).ToArray(),
                "non-recommended Motorbolt partner ids");
            AssertIntegerList([2, 3],
                nonRecommendedPayload.OperateTypes.Select(value => (long)value).ToArray(),
                "non-recommended Motorbolt operation types");
            AssertEqual(0, ReadResponsePayload<PartnerCarryResponse>(
                harness.ReadPacket("non-recommended Motorbolt PartnerCarryResponse"),
                nameof(PartnerCarryResponse)).Code,
                "non-recommended Motorbolt PartnerCarryResponse code");
            AssertEqual(1041005, motorbolt.CharacterId, "non-recommended Motorbolt state");
            AssertEqual(0, previouslyCarried.CharacterId, "non-recommended Motorbolt displaced state");

            PartnerData nondeployedPartner = new()
            {
                Id = 50,
                TemplateId = 16_290_000,
                CharacterId = 1131004
            };
            character.Partners.Add(nondeployedPartner);

            const int partnerPreFightPacketId = 17_114;
            InvokeRequestHandler(harness, nameof(PreFightRequest), partnerPreFightPacketId,
                new PreFightRequest
                {
                    PreFightData = new PreFightRequest.PreFightRequestPreFightData
                    {
                        StageId = 10_101_101,
                        CardIds = [1021005, 1041005, 1021001],
                        RobotIds = []
                    }
                });
            PreFightResponse partnerPreFight = ReadResponsePayload<PreFightResponse>(
                harness.ReadPacket("partner PreFightResponse"),
                nameof(PreFightResponse));
            PreFightResponse.PreFightResponseFightData.PreFightResponseFightDataRoleData playerRole =
                partnerPreFight.FightData.RoleData.Single(role => role.Id == harness.Session.player.PlayerData.Id);
            PartnerData firstFightPartner = ReadFightPartner(playerRole.NpcData[0], "first deployed character");
            PartnerData secondFightPartner = ReadFightPartner(playerRole.NpcData[1], "second deployed character");
            AssertFightPartnerAbsent(playerRole.NpcData[2], "third deployed character");
            AssertEqual(3, playerRole.NpcData.Count, "PreFightResponse excludes nondeployed partner NPC entries");
            AssertEqual(partner.Id, firstFightPartner.Id, "PreFightResponse first character partner id");
            AssertEqual(partner.TemplateId, firstFightPartner.TemplateId, "PreFightResponse first character partner template");
            AssertEqual(1021005, firstFightPartner.CharacterId, "PreFightResponse first character partner assignment");
            AssertEqual(motorbolt.Id, secondFightPartner.Id, "PreFightResponse second character partner id");
            AssertEqual(motorbolt.TemplateId, secondFightPartner.TemplateId, "PreFightResponse second character partner template");
            AssertEqual(1041005, secondFightPartner.CharacterId, "PreFightResponse second character partner assignment");

            InvokeRequestHandler(harness, nameof(PartnerCarryRequest), 17_115,
                new PartnerCarryRequest { PartnerId = partner.Id, CharacterId = 9999999 });
            AssertEqual(1, ReadResponsePayload<PartnerCarryResponse>(
                harness.ReadPacket("invalid-character PartnerCarryResponse"),
                nameof(PartnerCarryResponse)).Code,
                "invalid-character PartnerCarryResponse code");
            AssertEqual(1021005, partner.CharacterId, "invalid-character request preserves partner state");

            InvokeRequestHandler(harness, nameof(PartnerCarryRequest), 17_116,
                new PartnerCarryRequest { PartnerId = motorbolt.Id, CharacterId = 0 });
            Packet.Push unequipPush = MessagePackSerializer.Deserialize<Packet.Push>(
                harness.ReadPacket("Motorbolt unequip partner push").Content);
            NotifyPartnerDataList unequipPayload =
                MessagePackSerializer.Deserialize<NotifyPartnerDataList>(unequipPush.Content);
            AssertIntegerList([49], unequipPayload.PartnerDataList.Select(value => (long)value.Id).ToArray(),
                "Motorbolt unequip partner ids");
            AssertIntegerList([3], unequipPayload.OperateTypes.Select(value => (long)value).ToArray(),
                "Motorbolt unequip operation types");
            AssertEqual(1291, motorbolt.SkillList.Single(skill => skill.Type == 1).Id,
                "Motorbolt unequip active skill returns to element one");
            AssertEqual(0, ReadResponsePayload<PartnerCarryResponse>(
                harness.ReadPacket("Motorbolt unequip PartnerCarryResponse"),
                nameof(PartnerCarryResponse)).Code,
                "Motorbolt unequip PartnerCarryResponse code");

            int savesBeforeBreakAway = characterCollection.ReplaceOneCalls;
            InvokeRequestHandler(harness, nameof(PartnerBreakAwayRequest), 17_117,
                new PartnerBreakAwayRequest { PartnerId = partner.Id });
            Packet.Push breakAwayPush = MessagePackSerializer.Deserialize<Packet.Push>(
                harness.ReadPacket("PartnerBreakAwayRequest partner push").Content);
            AssertEqual(nameof(NotifyPartnerDataList), breakAwayPush.Name, "PartnerBreakAwayRequest push name");
            NotifyPartnerDataList breakAwayPayload =
                MessagePackSerializer.Deserialize<NotifyPartnerDataList>(breakAwayPush.Content);
            AssertIntegerList([partner.Id],
                breakAwayPayload.PartnerDataList.Select(value => (long)value.Id).ToArray(),
                "PartnerBreakAwayRequest partner ids");
            AssertIntegerList([3], breakAwayPayload.OperateTypes.Select(value => (long)value).ToArray(),
                "PartnerBreakAwayRequest operation types");
            AssertEqual(0, breakAwayPayload.PartnerDataList.Single().CharacterId,
                "PartnerBreakAwayRequest pushed unequipped state");
            AssertEqual(0, ReadResponsePayload<PartnerBreakAwayResponse>(
                harness.ReadPacket("PartnerBreakAwayResponse"),
                nameof(PartnerBreakAwayResponse)).Code,
                "PartnerBreakAwayResponse code");
            AssertEqual(0, partner.CharacterId, "PartnerBreakAwayRequest durable state");
            AssertEqual(savesBeforeBreakAway + 1, characterCollection.ReplaceOneCalls,
                "PartnerBreakAwayRequest persists Character");

            InvokeRequestHandler(harness, nameof(PartnerBreakAwayRequest), 17_118,
                new PartnerBreakAwayRequest { PartnerId = partner.Id });
            AssertEqual(1, ReadResponsePayload<PartnerBreakAwayResponse>(
                harness.ReadPacket("already-unequipped PartnerBreakAwayResponse"),
                nameof(PartnerBreakAwayResponse)).Code,
                "already-unequipped PartnerBreakAwayResponse code");
            AssertEqual(savesBeforeBreakAway + 1, characterCollection.ReplaceOneCalls,
                "already-unequipped PartnerBreakAwayRequest avoids save");
            AssertNoExtraPacket("already-unequipped PartnerBreakAwayRequest");

            InvokeRequestHandler(harness, nameof(PartnerBreakAwayRequest), 17_119,
                new PartnerBreakAwayRequest { PartnerId = int.MaxValue });
            AssertEqual(1, ReadResponsePayload<PartnerBreakAwayResponse>(
                harness.ReadPacket("missing PartnerBreakAwayResponse"),
                nameof(PartnerBreakAwayResponse)).Code,
                "missing PartnerBreakAwayResponse code");
            AssertEqual(savesBeforeBreakAway + 1, characterCollection.ReplaceOneCalls,
                "missing PartnerBreakAwayRequest avoids save");
            AssertNoExtraPacket("missing PartnerBreakAwayRequest");
        }

        private static void AssertPartnerUpdate(Packet packet, PartnerData expected, string name)
        {
            AssertEqual(Packet.ContentType.Push, packet.Type, $"{name} packet type");
            Packet.Push push = MessagePackSerializer.Deserialize<Packet.Push>(packet.Content);
            AssertEqual(nameof(NotifyPartnerDataList), push.Name, $"{name} packet name");
            NotifyPartnerDataList payload = MessagePackSerializer.Deserialize<NotifyPartnerDataList>(push.Content);
            AssertEqual(expected.Id, payload.PartnerDataList.Single().Id, $"{name} partner id");
            AssertIntegerList([2], payload.OperateTypes.Select(value => (long)value).ToArray(), $"{name} operation type");
        }

        private static void ValidateEquipResonanceCompatibility()
        {
            EquipResonanceRequest request = MessagePackSerializer.Deserialize<EquipResonanceRequest>(
                MessagePackSerializer.Serialize(new EquipResonanceRequest
                {
                    EquipId = 2848,
                    Slots = [3],
                    UseItemId = 3002,
                    SelectSkillIds = [102],
                    CharacterId = 1021007,
                    SelectType = EquipResonanceType.WeaponSkill
                }));
            if (request.EquipId != 2848
                || request.UseItemId != 3002
                || request.CharacterId != 1021007
                || request.SelectType != EquipResonanceType.WeaponSkill
                || request.SelectSkillIds is not { Count: 1 }
                || request.SelectSkillIds[0] != 102)
            {
                throw new InvalidDataException("EquipResonanceRequest does not preserve the current client contract.");
            }

            ResonanceInfo resonance = new()
            {
                Slot = 3,
                Type = EquipResonanceType.WeaponSkill,
                CharacterId = 1021007,
                TemplateId = 102,
                UseItemId = 3002,
                IsUseEquip = false
            };
            string responseJson = MessagePackSerializer.ConvertToJson(
                MessagePackSerializer.Serialize(new EquipResonanceResponse { ResonanceDatas = [resonance] }));
            JObject response = JObject.Parse(responseJson);
            if (response["ResonanceDatas"] is not JArray { Count: 1 } resonanceDatas
                || resonanceDatas[0]?["UseItemId"]?.Value<int>() != 3002
                || resonanceDatas[0]?["CharacterId"]?.Value<int>() != 1021007
                || resonanceDatas[0]?["Type"]?.Value<int>() != (int)EquipResonanceType.WeaponSkill
                || resonanceDatas[0]?["TemplateId"]?.Value<int>() != request.SelectSkillIds[0])
            {
                throw new InvalidDataException("EquipResonanceResponse does not match the current client contract.");
            }

            EquipResonanceConfirmRequest confirm = MessagePackSerializer.Deserialize<EquipResonanceConfirmRequest>(
                MessagePackSerializer.Serialize(new EquipResonanceConfirmRequest
                {
                    EquipId = 1607,
                    Slot = 1,
                    IsUse = true
                }));
            EquipData pendingRoundTrip = MessagePackSerializer.Deserialize<EquipData>(
                MessagePackSerializer.Serialize(new EquipData
                {
                    Id = 1607,
                    UnconfirmedResonanceInfo = [resonance]
                }));
            if (confirm.EquipId != 1607
                || confirm.Slot != 1
                || !confirm.IsUse
                || pendingRoundTrip.UnconfirmedResonanceInfo is not [{ TemplateId: 102 }])
            {
                throw new InvalidDataException("Equip resonance confirmation does not preserve pending state.");
            }

            ValidateEquipResonanceSelectionAndSwapBehavior();
            ValidateWeaponResonanceMaterialBehavior();
            ValidateMemoryResonanceCharacterBinding();
            ValidateEquipAwakeBehavior();
            ValidateEquipQuickAwakeBehavior();
            ValidateEquipQuickResonanceChipBehavior();
            ValidateEquipQuickAttributeResonanceBehavior();


        }

        private static void ValidateEquipQuickResonanceChipBehavior()
        {
            EquipQuickResonanceChipRequest captured = MessagePackSerializer.Deserialize<EquipQuickResonanceChipRequest>(
                MessagePackSerializer.Serialize(new EquipQuickResonanceChipRequest
                {
                    Slot = 1,
                    SelectType = EquipResonanceType.CharacterSkill,
                    EquipIds = [497],
                    SelectSkillId = 102716,
                    UseItemId = 3005,
                    CharacterId = 1021007
                }));
            AssertEqual(1, captured.Slot, "captured quick resonance Slot");
            AssertEqual((int)EquipResonanceType.CharacterSkill, (int)captured.SelectType,
                "captured quick resonance SelectType");
            AssertIntegerList([497], captured.EquipIds.Select(Convert.ToInt64).ToArray(),
                "captured quick resonance EquipIds");
            AssertEqual(102716, captured.SelectSkillId, "captured quick resonance SelectSkillId");
            AssertEqual(3005, captured.UseItemId, "captured quick resonance UseItemId");
            AssertEqual(1021007, captured.CharacterId, "captured quick resonance CharacterId");

            EquipData capturedEquip = new()
            {
                Id = 1361,
                TemplateId = 3016036,
                Level = 45,
                Breakthrough = 4,
                ResonanceInfo =
                [
                    new ResonanceInfo
                    {
                        Slot = 2,
                        Type = EquipResonanceType.CharacterSkill,
                        CharacterId = 1261003,
                        TemplateId = 126323,
                        UseItemId = 3005
                    }
                ]
            };
            AscNet.Common.Database.Character capturedCharacter = new()
            {
                Uid = 16_086,
                Characters = [new CharacterData { Id = 1261003 }],
                Equips = [capturedEquip],
                Fashions = []
            };
            AscNet.Common.Database.Inventory capturedInventory = new()
            {
                Uid = capturedCharacter.Uid,
                Items = [new Item { Id = 3005, Count = 1 }]
            };
            using (LoopbackSessionHarness capturedHarness = new(capturedCharacter, inventory: capturedInventory))
            {
                InvokeRequestHandler(capturedHarness, nameof(EquipQuickResonanceChipRequest), 16_086,
                    new EquipQuickResonanceChipRequest
                    {
                        CharacterId = 1261003,
                        SelectType = (EquipResonanceType)2,
                        EquipIds = [1361],
                        SelectSkillId = 126316,
                        UseItemId = 3005,
                        Slot = 1
                    });
                NotifyArchiveEquip archivePush = ReadPushPayload<NotifyArchiveEquip>(
                    capturedHarness, nameof(NotifyArchiveEquip), "captured stale-table archive push", maxPacketsToRead: 8);
                NotifyArchiveEquip.NotifyArchiveEquipEquip archiveEquip = archivePush.Equips.Single();
                AssertEqual(3_016_036L, Convert.ToInt64(archiveEquip.Id), "captured stale-table archive template");
                AssertEqual(45, archiveEquip.Level, "captured stale-table archive level");
                AssertEqual(4, archiveEquip.Breakthrough, "captured stale-table archive breakthrough");
                AssertEqual(2, archiveEquip.ResonanceCount, "captured stale-table archive resonance count");
                NotifyItemDataList itemPush = ReadPushPayload<NotifyItemDataList>(
                    capturedHarness, nameof(NotifyItemDataList), "captured stale-table material push");
                AssertEqual(0L, itemPush.ItemDataList.Single().Count, "captured item 3005 deduction");
                EquipQuickResonanceChipResponse response = ReadResponsePayload<EquipQuickResonanceChipResponse>(
                    capturedHarness, 16_086, nameof(EquipQuickResonanceChipResponse),
                    "captured stale-table response", maxPacketsToRead: 8);
                AssertEqual(0, response.Code, "captured stale-table response code");
                AssertIntegerList([1361], response.SuccessEquipIds.Select(Convert.ToInt64).ToArray(),
                    "captured stale-table success ids");
                AssertEqual(126323, capturedEquip.ResonanceInfo.Single(value => value.Slot == 2).TemplateId,
                    "captured retail lower-slot skill is preserved");
                AssertEqual(126316, capturedEquip.ResonanceInfo.Single(value => value.Slot == 1).TemplateId,
                    "captured upper-slot selected skill persisted in memory");
                EquipData persistedCapturedEquip = MessagePackSerializer.Deserialize<EquipData>(
                    MessagePackSerializer.Serialize(capturedEquip));
                AssertEqual(126316,
                    persistedCapturedEquip.ResonanceInfo.Single(value => value.Slot == 1).TemplateId,
                    "captured selected skill survives login persistence round trip");

                capturedInventory.Items.Single(value => value.Id == 3005).Count = 1;
                InvokeRequestHandler(capturedHarness, nameof(EquipQuickResonanceChipRequest), 16_086,
                    new EquipQuickResonanceChipRequest
                    {
                        CharacterId = 1261003,
                        SelectType = EquipResonanceType.CharacterSkill,
                        EquipIds = [1361],
                        SelectSkillId = 126323,
                        UseItemId = 3005,
                        Slot = 2
                    });
                _ = ReadPushPayload<NotifyArchiveEquip>(
                    capturedHarness, nameof(NotifyArchiveEquip), "lower-slot quick archive push", maxPacketsToRead: 8);
                NotifyItemDataList lowerItemPush = ReadPushPayload<NotifyItemDataList>(
                    capturedHarness, nameof(NotifyItemDataList), "lower-slot quick material push");
                AssertEqual(0L, lowerItemPush.ItemDataList.Single().Count, "lower-slot item 3005 deduction");
                AssertEqual(0, ReadResponsePayload<EquipQuickResonanceChipResponse>(
                    capturedHarness, 16_086, nameof(EquipQuickResonanceChipResponse),
                    "lower-slot quick response", maxPacketsToRead: 8).Code, "lower-slot quick response code");
                AssertEqual(126316, capturedEquip.ResonanceInfo.Single(value => value.Slot == 1).TemplateId,
                    "lower-slot quick resonance preserves upper slot");
                AssertEqual(126323, capturedEquip.ResonanceInfo.Single(value => value.Slot == 2).TemplateId,
                    "lower-slot selected skill persisted");
                EquipData persistedLowerEquip = MessagePackSerializer.Deserialize<EquipData>(
                    MessagePackSerializer.Serialize(capturedEquip));
                AssertEqual(126323,
                    persistedLowerEquip.ResonanceInfo.Single(value => value.Slot == 2).TemplateId,
                    "lower-slot selected skill survives persistence round trip");

                capturedInventory.Items.Single(value => value.Id == 3005).Count = 1;
                InvokeRequestHandler(capturedHarness, nameof(EquipQuickResonanceChipRequest), 16_086,
                    new EquipQuickResonanceChipRequest
                    {
                        CharacterId = 1261003,
                        SelectType = EquipResonanceType.CharacterSkill,
                        EquipIds = [1361],
                        SelectSkillId = 126316,
                        UseItemId = 3005,
                        Slot = 2
                    });
                AssertEqual(20021114, ReadResponsePayload<EquipQuickResonanceChipResponse>(
                    capturedHarness.ReadPacket("upper-pool skill in lower-slot response"),
                    nameof(EquipQuickResonanceChipResponse)).Code,
                    "upper-pool skill is invalid in lower slot");
                AssertEqual(1L, capturedInventory.Items.Single(value => value.Id == 3005).Count,
                    "wrong-pool quick selection preserves material");
                AssertEqual(126323, capturedEquip.ResonanceInfo.Single(value => value.Slot == 2).TemplateId,
                    "wrong-pool quick selection preserves lower slot");
            }

            EquipData first = new()
            {
                Id = 497,
                TemplateId = 3046011,
                Level = 45,
                Breakthrough = 4,
                ResonanceInfo =
                [
                    new ResonanceInfo
                    {
                        Slot = 1,
                        Type = EquipResonanceType.CharacterSkill,
                        CharacterId = 1021007,
                        TemplateId = 102701,
                        UseItemId = 47
                    },
                    new ResonanceInfo
                    {
                        Slot = 2,
                        Type = EquipResonanceType.CharacterSkill,
                        CharacterId = 1021007,
                        TemplateId = 102717,
                        UseItemId = 47
                    }
                ]
            };
            EquipData second = new() { Id = 498, TemplateId = 3026001 };
            EquipData weapon = new() { Id = 499, TemplateId = 2016001 };
            AscNet.Common.Database.Character character = new()
            {
                Uid = 16_087,
                Characters = [new CharacterData { Id = 1021007 }],
                Equips = [first, second, weapon],
                Fashions = []
            };
            AscNet.Common.Database.Inventory inventory = new()
            {
                Uid = character.Uid,
                Items = [new Item { Id = 3005, Count = 4 }]
            };
            using LoopbackSessionHarness harness = new(character, inventory: inventory);

            InvokeRequestHandler(harness, nameof(EquipQuickResonanceChipRequest), 16_087, captured);
            NotifyArchiveEquip singleArchivePush = ReadPushPayload<NotifyArchiveEquip>(
                harness, nameof(NotifyArchiveEquip), "single quick resonance archive push", maxPacketsToRead: 8);
            AssertEqual(3_046_011L, Convert.ToInt64(singleArchivePush.Equips.Single().Id),
                "single quick resonance archive template");
            AssertEqual(45, singleArchivePush.Equips.Single().Level,
                "single quick resonance archive level");
            AssertEqual(4, singleArchivePush.Equips.Single().Breakthrough,
                "single quick resonance archive breakthrough");
            AssertEqual(2, singleArchivePush.Equips.Single().ResonanceCount,
                "single quick resonance archive resonance count");
            NotifyItemDataList singleItemPush = ReadPushPayload<NotifyItemDataList>(
                harness, nameof(NotifyItemDataList), "single quick resonance material push");
            AssertEqual(3L, singleItemPush.ItemDataList.Single().Count, "single quick resonance material cost");
            EquipQuickResonanceChipResponse singleResponse = ReadResponsePayload<EquipQuickResonanceChipResponse>(
                harness, 16_087, nameof(EquipQuickResonanceChipResponse), "single quick resonance response", maxPacketsToRead: 8);
            AssertEqual(0, singleResponse.Code, "single quick resonance response code");
            AssertIntegerList([497], singleResponse.SuccessEquipIds.Select(Convert.ToInt64).ToArray(),
                "single quick resonance successful equipment ids");
            AssertEqual(102716, first.ResonanceInfo.Single(value => value.Slot == 1).TemplateId,
                "quick reroll immediately replaces active resonance");
            AssertEqual(0, harness.Session.PendingEquipResonances.Count,
                "quick reroll creates no provisional session state");

            InvokeRequestHandler(harness, nameof(EquipQuickResonanceChipRequest), 16_088,
                new EquipQuickResonanceChipRequest
                {
                    Slot = 1,
                    SelectType = EquipResonanceType.CharacterSkill,
                    EquipIds = [497, 498],
                    SelectSkillId = 102716,
                    UseItemId = 3005,
                    CharacterId = 1021007
                });
            NotifyArchiveEquip multiArchivePush = ReadPushPayload<NotifyArchiveEquip>(
                harness, nameof(NotifyArchiveEquip), "multi quick resonance archive push", maxPacketsToRead: 8);
            AssertIntegerList([3046011, 3026001],
                multiArchivePush.Equips.Select(value => (long)value.Id).ToArray(),
                "multi quick resonance archive templates");
            AssertIntegerList([2, 1],
                multiArchivePush.Equips.Select(value => (long)value.ResonanceCount).ToArray(),
                "multi quick resonance archive resonance counts");
            NotifyItemDataList multiItemPush = ReadPushPayload<NotifyItemDataList>(
                harness, nameof(NotifyItemDataList), "multi quick resonance material push");
            AssertEqual(1L, multiItemPush.ItemDataList.Single().Count, "multi quick resonance total material cost");
            EquipQuickResonanceChipResponse multiResponse = ReadResponsePayload<EquipQuickResonanceChipResponse>(
                harness, 16_088, nameof(EquipQuickResonanceChipResponse), "multi quick resonance response", maxPacketsToRead: 8);
            AssertEqual(0, multiResponse.Code, "multi quick resonance response code");
            AssertIntegerList([497, 498], multiResponse.SuccessEquipIds.Select(Convert.ToInt64).ToArray(),
                "multi quick resonance successful equipment ids");
            AssertEqual(102716, second.ResonanceInfo.Single(value => value.Slot == 1).TemplateId,
                "quick first roll is immediately active");
            EquipData persisted = MessagePackSerializer.Deserialize<EquipData>(
                MessagePackSerializer.Serialize(second));
            AssertEqual(102716, persisted.ResonanceInfo.Single(value => value.Slot == 1).TemplateId,
                "quick resonance survives persistence round trip");

            InvokeRequestHandler(harness, nameof(EquipQuickResonanceChipRequest), 16_089,
                new EquipQuickResonanceChipRequest
                {
                    Slot = 1,
                    SelectType = EquipResonanceType.CharacterSkill,
                    EquipIds = [499],
                    SelectSkillId = 102716,
                    UseItemId = 3005,
                    CharacterId = 1021007
                });
            AssertEqual(20021115, ReadResponsePayload<EquipQuickResonanceChipResponse>(
                harness.ReadPacket("non-chip quick resonance response"),
                nameof(EquipQuickResonanceChipResponse)).Code, "non-chip quick resonance error");

            int firstSlotOneSkill = first.ResonanceInfo.Single(value => value.Slot == 1).TemplateId;
            int secondSlotOneSkill = second.ResonanceInfo.Single(value => value.Slot == 1).TemplateId;
            InvokeRequestHandler(harness, nameof(EquipQuickResonanceChipRequest), 16_090,
                new EquipQuickResonanceChipRequest
                {
                    Slot = 1,
                    SelectType = EquipResonanceType.CharacterSkill,
                    EquipIds = [497, 498],
                    SelectSkillId = 102716,
                    UseItemId = 3005,
                    CharacterId = 1021007
                });
            AssertEqual(20012004, ReadResponsePayload<EquipQuickResonanceChipResponse>(
                harness.ReadPacket("insufficient quick resonance response"),
                nameof(EquipQuickResonanceChipResponse)).Code, "insufficient quick resonance error");
            AssertEqual(firstSlotOneSkill, first.ResonanceInfo.Single(value => value.Slot == 1).TemplateId,
                "insufficient material preserves first target");
            AssertEqual(secondSlotOneSkill, second.ResonanceInfo.Single(value => value.Slot == 1).TemplateId,
                "insufficient material preserves second target");
            AssertEqual(1L, inventory.Items.Single(value => value.Id == 3005).Count,
                "insufficient quick resonance preserves material");

            foreach (EquipQuickResonanceChipRequest invalid in new[]
            {
                new EquipQuickResonanceChipRequest
                {
                    Slot = 3, SelectType = EquipResonanceType.CharacterSkill, EquipIds = [497],
                    SelectSkillId = 102716, UseItemId = 3005, CharacterId = 1021007
                },
                new EquipQuickResonanceChipRequest
                {
                    Slot = 1, SelectType = EquipResonanceType.Attrib, EquipIds = [497],
                    SelectSkillId = 102716, UseItemId = 3005, CharacterId = 1021007
                },
                new EquipQuickResonanceChipRequest
                {
                    Slot = 1, SelectType = EquipResonanceType.CharacterSkill, EquipIds = [497],
                    SelectSkillId = 102721, UseItemId = 3005, CharacterId = 1021007
                },
                new EquipQuickResonanceChipRequest
                {
                    Slot = 1, SelectType = EquipResonanceType.CharacterSkill, EquipIds = [497],
                    SelectSkillId = 102716, UseItemId = 3005, CharacterId = 1021006
                },
                new EquipQuickResonanceChipRequest
                {
                    Slot = 1, SelectType = EquipResonanceType.CharacterSkill, EquipIds = [497, 497],
                    SelectSkillId = 102716, UseItemId = 3005, CharacterId = 1021007
                },
                new EquipQuickResonanceChipRequest
                {
                    Slot = 1, SelectType = EquipResonanceType.CharacterSkill, EquipIds = [497, 50_000],
                    SelectSkillId = 102716, UseItemId = 3005, CharacterId = 1021007
                }
            })
            {
                InvokeRequestHandler(harness, nameof(EquipQuickResonanceChipRequest), 16_091, invalid);
                AssertEqual(20021114, ReadResponsePayload<EquipQuickResonanceChipResponse>(
                    harness.ReadPacket("invalid quick resonance response"),
                    nameof(EquipQuickResonanceChipResponse)).Code, "quick resonance parameter error");
            }
        }
        private static void ValidateEquipQuickAttributeResonanceBehavior()
        {
            List<EquipTable> equipTables = TableReaderV2.Parse<EquipTable>();
            List<EquipResonanceTable> resonanceTables = TableReaderV2.Parse<EquipResonanceTable>();
            List<AttribPoolTable> attributeTables = TableReaderV2.Parse<AttribPoolTable>();
            List<EquipResonanceUseItemTable> useItemTables =
                TableReaderV2.Parse<EquipResonanceUseItemTable>();
            List<(EquipTable Equip, EquipResonanceTable Resonance, EquipResonanceUseItemTable Cost)> targets =
                resonanceTables
                    .Select(resonance => (
                        Equip: equipTables.Find(equip => equip.Id == resonance.Id),
                        Resonance: resonance,
                        Cost: useItemTables.Find(cost => cost.Id == resonance.Id)))
                    .Where(value => value.Equip is { Site: >= 1 and <= 6, Quality: 6 }
                        && value.Resonance.AttribPoolId.ElementAtOrDefault(0) > 0
                        && value.Cost?.SelectSkillItemId > 0
                        && value.Cost.SelectSkillItemCount > 0)
                    .Select(value => (value.Equip!, value.Resonance, value.Cost!))
                    .Take(5)
                    .ToList();
            AssertEqual(5, targets.Count, "table-backed attribute quick resonance target count");
            int attributePoolId = targets[0].Resonance.AttribPoolId[0];
            AttribPoolTable selectedAttribute = attributeTables.First(attribute =>
                attribute.PoolId == attributePoolId
                && attribute.Name == "Ex - Precision Attack"
                && targets.All(target => target.Resonance.AttribPoolId[0] == attribute.PoolId));
            int useItemId = targets[0].Cost.SelectSkillItemId!.Value;
            if (targets.Any(target => target.Cost.SelectSkillItemId != useItemId))
                throw new InvalidDataException("Selected quick-resonance material is not shared by table-backed targets.");
            int selectedCharacterId = TableReaderV2.Parse<CharacterTable>().First().Id;

            int Cost(EquipResonanceUseItemTable recipe) => recipe.SelectSkillItemCount!.Value;
            EquipQuickResonanceChipRequest Request(IEnumerable<uint> ids) => new()
            {
                Slot = 1,
                SelectType = EquipResonanceType.Attrib,
                EquipIds = ids.Select(Convert.ToInt32).ToList(),
                SelectSkillId = selectedAttribute.Id,
                UseItemId = useItemId,
                CharacterId = selectedCharacterId
            };
            EquipData MakeEquip(int id, int targetIndex) => new()
            {
                Id = Convert.ToUInt32(id),
                TemplateId = Convert.ToUInt32(targets[targetIndex].Equip.Id),
                Level = 1,
                Breakthrough = 0,
                CharacterId = selectedCharacterId,
                ResonanceInfo = targetIndex == 0
                    ? [new ResonanceInfo
                    {
                        Slot = 2,
                        Type = EquipResonanceType.Attrib,
                        CharacterId = 0,
                        TemplateId = selectedAttribute.Id
                    }]
                    : []
            };

            EquipData singleEquip = MakeEquip(91_000, 0);
            AscNet.Common.Database.Character singleCharacter = new()
            {
                Characters = [new CharacterData { Id = Convert.ToUInt32(selectedCharacterId) }],
                Equips = [singleEquip]
            };
            Inventory singleInventory = new() { Items = [] };
            singleInventory.Items.Add(new Item { Id = useItemId, Count = Cost(targets[0].Cost) });
            using (LoopbackSessionHarness singleHarness =
                new(singleCharacter, inventory: singleInventory))
            {
                InvokeRequestHandler(singleHarness, nameof(EquipQuickResonanceChipRequest), 16_092,
                    Request([singleEquip.Id]));
                _ = ReadPushPayload<NotifyArchiveEquip>(
                    singleHarness, nameof(NotifyArchiveEquip), "single attribute archive push", maxPacketsToRead: 8);
                _ = ReadPushPayload<NotifyItemDataList>(
                    singleHarness, nameof(NotifyItemDataList), "single attribute material push");
                EquipQuickResonanceChipResponse response =
                    ReadResponsePayload<EquipQuickResonanceChipResponse>(
                        singleHarness, 16_092, nameof(EquipQuickResonanceChipResponse),
                        "single attribute response", maxPacketsToRead: 8);
                AssertEqual(0, response.Code, "single attribute response code");
                AssertIntegerList([singleEquip.Id], response.SuccessEquipIds.Select(Convert.ToInt64).ToArray(),
                    "single attribute success ids");
                ResonanceInfo applied = singleEquip.ResonanceInfo.Single(value => value.Slot == 1);
                AssertEqual((int)EquipResonanceType.Attrib, (int)applied.Type,
                    "single selected attribute type");
                AssertEqual(selectedAttribute.Id, applied.TemplateId, "single selected attribute id");
                AssertEqual(selectedCharacterId, applied.CharacterId,
                    "attribute resonance preserves selected character binding");
            }

            List<EquipData> batchEquips = Enumerable.Range(0, targets.Count)
                .Select(index => MakeEquip(91_100 + index, index))
                .ToList();
            AscNet.Common.Database.Character batchCharacter = new()
            {
                Characters = [new CharacterData { Id = Convert.ToUInt32(selectedCharacterId) }],
                Equips = batchEquips
            };
            int aggregateCost = targets.Sum(target => Cost(target.Cost));
            Inventory batchInventory = new() { Items = [] };
            batchInventory.Items.Add(new Item { Id = useItemId, Count = aggregateCost });
            using LoopbackSessionHarness batchHarness =
                new(batchCharacter, inventory: batchInventory);
            InvokeRequestHandler(batchHarness, nameof(EquipQuickResonanceChipRequest), 16_093,
                Request(batchEquips.Select(equip => equip.Id)));
            NotifyArchiveEquip archive = ReadPushPayload<NotifyArchiveEquip>(
                batchHarness, nameof(NotifyArchiveEquip), "five-target attribute archive push", maxPacketsToRead: 8);
            AssertIntegerList([2, 1, 1, 1, 1],
                archive.Equips.Select(value => (long)value.ResonanceCount).ToArray(),
                "five-target attribute archive resonance counts");
            NotifyItemDataList materialPush = ReadPushPayload<NotifyItemDataList>(
                batchHarness, nameof(NotifyItemDataList), "five-target attribute material push");
            AssertEqual(0L, materialPush.ItemDataList.Single().Count,
                "five-target aggregate selected-material cost");
            EquipQuickResonanceChipResponse batchResponse =
                ReadResponsePayload<EquipQuickResonanceChipResponse>(
                    batchHarness, 16_093, nameof(EquipQuickResonanceChipResponse),
                    "five-target attribute response", maxPacketsToRead: 8);
            AssertEqual(0, batchResponse.Code, "five-target attribute response code");
            AssertIntegerList(batchEquips.Select(equip => (long)equip.Id).ToArray(),
                batchResponse.SuccessEquipIds.Select(Convert.ToInt64).ToArray(),
                "five-target attribute all-selected success ids");
            foreach (EquipData equip in batchEquips)
            {
                ResonanceInfo applied = equip.ResonanceInfo.Single(value => value.Slot == 1);
                AssertEqual(selectedAttribute.Id, applied.TemplateId,
                    "five-target selected attribute persisted in memory");
                EquipData persisted = MessagePackSerializer.Deserialize<EquipData>(
                    MessagePackSerializer.Serialize(equip));
                AssertEqual(selectedAttribute.Id,
                    persisted.ResonanceInfo.Single(value => value.Slot == 1).TemplateId,
                    "five-target selected attribute persistence round trip");
            }

            (EquipTable Equip, EquipResonanceTable Resonance, EquipResonanceUseItemTable Cost) invalidTarget =
                resonanceTables
                    .Select(resonance => (
                        Equip: equipTables.Find(equip => equip.Id == resonance.Id),
                        Resonance: resonance,
                        Cost: useItemTables.Find(cost => cost.Id == resonance.Id)))
                    .Where(value => value.Equip is { Site: >= 1 and <= 6 }
                        && value.Cost is not null
                        && value.Resonance.AttribPoolId.ElementAtOrDefault(0) > 0
                        && !attributeTables.Any(attribute =>
                            attribute.PoolId == value.Resonance.AttribPoolId[0]
                            && attribute.Id == selectedAttribute.Id))
                    .Select(value => (value.Equip!, value.Resonance, value.Cost!))
                    .First();
            EquipData validAtomicTarget = MakeEquip(91_200, 0);
            EquipData invalidAtomicTarget = new()
            {
                Id = 91_201,
                TemplateId = Convert.ToUInt32(invalidTarget.Equip.Id),
                ResonanceInfo = []
            };
            AscNet.Common.Database.Character atomicCharacter = new()
            {
                Characters = [new CharacterData { Id = Convert.ToUInt32(selectedCharacterId) }],
                Equips = []
            };
            atomicCharacter.Equips.AddRange([validAtomicTarget, invalidAtomicTarget]);
            int mixedUseItemId = targets[0].Cost.ItemId.First(itemId =>
                invalidTarget.Cost.ItemId.Contains(itemId));
            int ConfiguredCost(EquipResonanceUseItemTable recipe, int itemId) =>
                recipe.ItemCount[recipe.ItemId.IndexOf(itemId)];
            int mixedMaterialCost = ConfiguredCost(targets[0].Cost, mixedUseItemId)
                + ConfiguredCost(invalidTarget.Cost, mixedUseItemId);
            Inventory atomicInventory = new() { Items = [] };
            atomicInventory.Items.Add(new Item { Id = mixedUseItemId, Count = mixedMaterialCost });
            if (mixedUseItemId != useItemId)
                atomicInventory.Items.Add(new Item { Id = useItemId, Count = Cost(targets[0].Cost) * 2 });
            using LoopbackSessionHarness atomicHarness =
                new(atomicCharacter, inventory: atomicInventory);
            InvokeRequestHandler(atomicHarness, nameof(EquipQuickResonanceChipRequest), 16_094,
                new EquipQuickResonanceChipRequest
                {
                    Slot = 1,
                    SelectType = EquipResonanceType.Attrib,
                    EquipIds = [Convert.ToInt32(validAtomicTarget.Id), Convert.ToInt32(invalidAtomicTarget.Id)],
                    SelectSkillId = selectedAttribute.Id,
                    UseItemId = mixedUseItemId,
                    CharacterId = selectedCharacterId
                });
            AssertEqual(20021114, ReadResponsePayload<EquipQuickResonanceChipResponse>(
                atomicHarness.ReadPacket("mixed-pool attribute response"),
                nameof(EquipQuickResonanceChipResponse)).Code,
                "attribute invalid for one target parameter error");
            AssertEqual(1, validAtomicTarget.ResonanceInfo.Count,
                "mixed-pool failure preserves valid target existing lower slot");
            AssertEqual(0, invalidAtomicTarget.ResonanceInfo.Count,
                "mixed-pool failure preserves invalid target");
            long atomicMaterial = atomicInventory.Items.Single(item => item.Id == mixedUseItemId).Count;

            InvokeRequestHandler(atomicHarness, nameof(EquipQuickResonanceChipRequest), 16_095,
                Request([validAtomicTarget.Id, validAtomicTarget.Id]));
            AssertEqual(20021114, ReadResponsePayload<EquipQuickResonanceChipResponse>(
                atomicHarness.ReadPacket("duplicate attribute response"),
                nameof(EquipQuickResonanceChipResponse)).Code, "attribute duplicate target parameter error");
            AssertEqual(atomicMaterial,
                atomicInventory.Items.Single(item => item.Id == mixedUseItemId).Count,
                "duplicate failure preserves material");

            atomicInventory.Items.Single(item => item.Id == useItemId).Count =
                Cost(targets[0].Cost) * 2 - 1;
            EquipData secondValidTarget = MakeEquip(91_202, 0);
            atomicCharacter.Equips.Add(secondValidTarget);
            InvokeRequestHandler(atomicHarness, nameof(EquipQuickResonanceChipRequest), 16_096,
                Request([validAtomicTarget.Id, secondValidTarget.Id]));
            AssertEqual(20012004, ReadResponsePayload<EquipQuickResonanceChipResponse>(
                atomicHarness.ReadPacket("aggregate-insufficient attribute response"),
                nameof(EquipQuickResonanceChipResponse)).Code,
                "attribute aggregate insufficient material error");
            AssertEqual(false, secondValidTarget.ResonanceInfo.Any(value => value.Slot == 1),
                "aggregate-insufficient failure does not apply the requested slot");
            AssertEqual(Cost(targets[0].Cost) * 2 - 1,
                atomicInventory.Items.Single(item => item.Id == useItemId).Count,
                "aggregate-insufficient failure preserves material");
        }


        private static void ValidateLiveResonanceRelog(long uid)
        {
            AscNet.Common.Database.Player player = AscNet.Common.Database.Player.TryFromPlayerId(uid)
                ?? throw new InvalidDataException("Live account player data was not found.");
            AscNet.Common.Database.Character first = AscNet.Common.Database.Character.FromUid(uid, player.GatherRewards);
            AscNet.Common.Database.Character second = AscNet.Common.Database.Character.FromUid(uid, player.GatherRewards);
            List<EquipData> equippedMemories = second.Equips
                .Where(equip => equip.CharacterId > 0
                    && AscNet.Common.Database.Character.ResolveEquipTemplate(equip.TemplateId) is { Site: > 0 })
                .Where(equip => equip.ResonanceInfo.Count > 0 || equip.AwakeSlotList.Count > 0)
                .ToList();
            if (equippedMemories.Count == 0)
                throw new InvalidDataException("Live account has no equipped resonated Memories.");

            int ordinaryCount = equippedMemories.Sum(equip => equip.ResonanceInfo.Count(resonance =>
                resonance.CharacterId == equip.CharacterId));
            int awakeCount = equippedMemories.Sum(equip =>
            {
                HashSet<int> awakeSlots = equip.AwakeSlotList
                    .Select(value => Convert.ToInt32((object)value))
                    .ToHashSet();
                return equip.ResonanceInfo.Count(resonance =>
                    resonance.CharacterId == equip.CharacterId && awakeSlots.Contains(resonance.Slot));
            });
            int activeCount = equippedMemories.Sum(equip => equip.ResonanceInfo.Count);
            int activeAwakeCount = equippedMemories.Sum(equip =>
                equip.AwakeSlotList.Select(value =>
                        Convert.ToInt32((object)value))
                    .Distinct()
                    .Count(slot => equip.ResonanceInfo.Any(resonance => resonance.Slot == slot)));
            AssertEqual(activeCount, ordinaryCount,
                "live client ordinary predicate counts every active equipped Memory resonance");
            AssertEqual(activeAwakeCount, awakeCount,
                "live client hypertune predicate counts every awakened active equipped Memory resonance");

            using LoopbackSessionHarness harness = new(second);
            MethodInfo buildNotifyLogin = RequiredMethod(
                RequiredAscNetGameServerType("AscNet.GameServer.Handlers.AccountModule"),
                "BuildNotifyLogin", BindingFlags.Static | BindingFlags.NonPublic, [typeof(Session)]);
            NotifyLogin wire = (NotifyLogin?)buildNotifyLogin.Invoke(null, [harness.Session])
                ?? throw new InvalidDataException("AccountModule.BuildNotifyLogin returned nil.");
            NotifyLogin roundTrip = MessagePackSerializer.Deserialize<NotifyLogin>(
                MessagePackSerializer.Serialize(wire));
            List<EquipData> served = roundTrip.EquipList
                .Where(equip => equippedMemories.Any(memory => memory.Id == equip.Id))
                .ToList();
            AssertEqual(equippedMemories.Count, served.Count, "served NotifyLogin equipped Memory count");
            AssertEqual(ordinaryCount, served.Sum(equip => equip.ResonanceInfo.Count(resonance =>
                resonance.CharacterId == equip.CharacterId)), "served NotifyLogin ordinary predicate");
            AssertEqual(awakeCount, served.Sum(equip =>
            {
                HashSet<int> awakeSlots = equip.AwakeSlotList.Select(value =>
                    Convert.ToInt32((object)value)).ToHashSet();
                return equip.ResonanceInfo.Count(resonance =>
                    resonance.CharacterId == equip.CharacterId && awakeSlots.Contains(resonance.Slot));
            }), "served NotifyLogin hypertune predicate");

            AssertEqual(first.Equips.Count, second.Equips.Count, "second Character.FromUid idempotent equip count");
        }

        private static void ValidateMemoryResonanceCharacterBinding()
        {
            const int characterId = 1121002;
            EquipData equip = new() { Id = 2970, TemplateId = 3016001 };
            AscNet.Common.Database.Character character = new()
            {
                Uid = 16_076,
                Characters = [new CharacterData { Id = characterId }],
                Equips = [equip],
                Fashions = []
            };
            AscNet.Common.Database.Inventory inventory = new()
            {
                Uid = character.Uid,
                Items = [new Item { Id = 47, Count = 1_755 }]
            };
            using LoopbackSessionHarness harness = new(character, inventory: inventory);
            InvokeRequestHandler(harness, nameof(EquipResonanceRequest), 16_076,
                new EquipResonanceRequest
                {
                    UseItemId = 47,
                    EquipId = 2970,
                    CharacterId = characterId,
                    Slots = [1],
                    SelectSkillIds = null
                });
            NotifyItemDataList firstPush = ReadPushPayload<NotifyItemDataList>(
                harness, nameof(NotifyItemDataList), "memory resonance item push");
            AssertEqual(1_170L, firstPush.ItemDataList.Single().Count, "captured first memory resonance cost");
            EquipResonanceResponse response = ReadResponsePayload<EquipResonanceResponse>(
                harness, 16_076, nameof(EquipResonanceResponse), "memory EquipResonanceResponse", maxPacketsToRead: 8);
            AssertEqual(characterId, response.ResonanceDatas.Single().CharacterId,
                "memory resonance preserves request CharacterId for hypertune eligibility");
            AssertEqual(1, equip.ResonanceInfo.Count,
                "captured first roll immediately becomes active");
            AssertEqual(0, harness.Session.PendingEquipResonances.Count,
                "captured first roll is not provisional");
            InvokeRequestHandler(harness, nameof(EquipResonanceRequest), 16_077,
                new EquipResonanceRequest
                {
                    UseItemId = 47,
                    EquipId = 2970,
                    CharacterId = characterId,
                    Slots = [1],
                    SelectSkillIds = null
                });
            _ = ReadPushPayload<NotifyItemDataList>(
                harness, nameof(NotifyItemDataList), "captured second-roll item push");
            _ = ReadResponsePayload<EquipResonanceResponse>(
                harness, 16_077, nameof(EquipResonanceResponse), "captured second EquipResonanceResponse", maxPacketsToRead: 8);
            AssertEqual(1, harness.Session.PendingEquipResonances.Count,
                "captured second roll against active is provisional");

            InvokeRequestHandler(harness, nameof(EquipResonanceConfirmRequest), 16_078,
                new EquipResonanceConfirmRequest { EquipId = 2970, Slot = 1, IsUse = false });
            AssertEqual(0, ReadResponsePayload<EquipResonanceConfirmResponse>(
                harness, 16_078, nameof(EquipResonanceConfirmResponse), "discarded memory resonance", maxPacketsToRead: 8).Code,
                "discarded memory resonance response");
            AssertEqual(0, harness.Session.PendingEquipResonances.Count,
                "discard removes reroll provisional");
            AssertEqual(1, equip.ResonanceInfo.Count,
                "discard keeps first-roll active result");

            InvokeRequestHandler(harness, nameof(EquipResonanceRequest), 16_079,
                new EquipResonanceRequest { UseItemId = 47, EquipId = 2970, CharacterId = characterId, Slots = [1] });
            NotifyItemDataList secondPush = ReadPushPayload<NotifyItemDataList>(
                harness, nameof(NotifyItemDataList), "captured third-roll item push");
            AssertEqual(0L, secondPush.ItemDataList.Single().Count, "captured third resonance cost");
            _ = ReadResponsePayload<EquipResonanceResponse>(
                harness, 16_079, nameof(EquipResonanceResponse), "captured third EquipResonanceResponse", maxPacketsToRead: 8);
            InvokeRequestHandler(harness, nameof(EquipResonanceConfirmRequest), 16_080,
                new EquipResonanceConfirmRequest { EquipId = 2970, Slot = 1, IsUse = true });
            _ = ReadResponsePayload<EquipResonanceConfirmResponse>(
                harness, 16_080, nameof(EquipResonanceConfirmResponse), "accepted memory resonance", maxPacketsToRead: 8);
            AssertEqual(1, equip.ResonanceInfo.Count, "accepted memory resonance becomes active");
            AssertEqual(0, equip.UnconfirmedResonanceInfo.Count, "accepted memory resonance clears pending");
            inventory.Items.Add(new Item { Id = 62738, Count = 613 });
            Type resonanceAccountModule = RequiredAscNetGameServerType("AscNet.GameServer.Handlers.AccountModule");
            MethodInfo resonanceBuildNotifyLogin = RequiredMethod(
                resonanceAccountModule,
                "BuildNotifyLogin",
                BindingFlags.Static | BindingFlags.NonPublic,
                [typeof(Session)]);
            NotifyLogin resonanceLogin = resonanceBuildNotifyLogin.Invoke(null, [harness.Session]) as NotifyLogin
                ?? throw new InvalidDataException("AccountModule.BuildNotifyLogin returned nil.");
            NotifyLogin resonanceLoginRoundTrip = MessagePackSerializer.Deserialize<NotifyLogin>(
                MessagePackSerializer.Serialize(resonanceLogin));
            Item loginMaterial = resonanceLoginRoundTrip.ItemList.Single(item => item.Id == 62738);
            AssertEqual(613L, loginMaterial.Count,
                "AccountModule.BuildNotifyLogin current resonance material 62738 count");
            InvokeRequestHandler(harness, nameof(EquipResonanceRequest), 16_080,
                new EquipResonanceRequest { UseItemId = 62738, EquipId = 2970, CharacterId = characterId, Slots = [2] });
            NotifyItemDataList tokenPush = ReadPushPayload<NotifyItemDataList>(
                harness, nameof(NotifyItemDataList), "150-token memory resonance item push");
            AssertEqual(0L, tokenPush.ItemDataList.Single().Count, "selected token resonance cost");
            _ = ReadResponsePayload<EquipResonanceResponse>(
                harness, 16_080, nameof(EquipResonanceResponse), "150-token memory resonance", maxPacketsToRead: 8);

            // 5-star memories do not bind to a character (CharacterId is omitted/0 and SelectSkillIds may be []).
            EquipData fiveStarMemory = new() { Id = 2971, TemplateId = 3015001, Level = 35 };
            character.Equips.Add(fiveStarMemory);
            inventory.Items.Single(item => item.Id == 62738).Count = 500;
            InvokeRequestHandler(harness, nameof(EquipResonanceRequest), 16_081_1,
                new EquipResonanceRequest { UseItemId = 62738, EquipId = 2971, CharacterId = null, Slots = [2], SelectSkillIds = [] });
            NotifyItemDataList fiveStarPush = ReadPushPayload<NotifyItemDataList>(
                harness, nameof(NotifyItemDataList), "5-star memory resonance item push");
            AssertEqual(254L, fiveStarPush.ItemDataList.Single().Count, "5-star memory resonance deducts 246 of item 62738");
            EquipResonanceResponse fiveStarResponse = ReadResponsePayload<EquipResonanceResponse>(
                harness, 16_081_1, nameof(EquipResonanceResponse), "5-star memory resonance response", maxPacketsToRead: 8);
            AssertEqual(0, fiveStarResponse.Code, "5-star memory resonance succeeds without CharacterId");
            AssertEqual(0, fiveStarResponse.ResonanceDatas.Single().CharacterId, "5-star memory resonance leaves CharacterId unbound");
            AssertEqual(EquipResonanceType.Attrib, fiveStarResponse.ResonanceDatas.Single().Type, "5-star memory resonance rolls Attrib");

            // 6-star memories still require a bound CharacterId.
            InvokeRequestHandler(harness, nameof(EquipResonanceRequest), 16_082_1,
                new EquipResonanceRequest { UseItemId = 62738, EquipId = 2970, CharacterId = null, Slots = [1] });
            AssertEqual(20021038, ReadResponsePayload<EquipResonanceResponse>(
                harness, 16_082_1, nameof(EquipResonanceResponse), "6-star memory without CharacterId", maxPacketsToRead: 8).Code,
                "6-star memory still rejects missing CharacterId");
            InvokeRequestHandler(harness, nameof(EquipResonanceConfirmRequest), 16_081,
                new EquipResonanceConfirmRequest { EquipId = 2970, Slot = 2, IsUse = false });
            _ = ReadResponsePayload<EquipResonanceConfirmResponse>(
                harness, 16_081, nameof(EquipResonanceConfirmResponse), "discarded 150-token resonance", maxPacketsToRead: 8);

            inventory.Items.Single(item => item.Id == 62738).Count = 612;
            InvokeRequestHandler(harness, nameof(EquipResonanceRequest), 16_082,
                new EquipResonanceRequest { UseItemId = 62738, EquipId = 2970, CharacterId = characterId, Slots = [2] });
            AssertEqual(20012004, ReadResponsePayload<EquipResonanceResponse>(
                harness.ReadPacket("insufficient-token memory resonance"), nameof(EquipResonanceResponse)).Code,
                "insufficient-token resonance error code");
            AssertEqual(612L, inventory.Items.Single(item => item.Id == 62738).Count,
                "insufficient-token resonance balance unchanged");
            AssertEqual(0, harness.Session.PendingEquipResonances.Count,
                "insufficient-token resonance does not mutate session pending state");
            inventory.Items.Add(new Item { Id = 29, Count = 414 });
            int activeCountBeforeInvalidSelection = equip.ResonanceInfo.Count;
            InvokeRequestHandler(harness, nameof(EquipResonanceRequest), 16_083,
                new EquipResonanceRequest
                {
                    UseItemId = 29,
                    EquipId = 2970,
                    CharacterId = characterId,
                    Slots = [2],
                    SelectSkillIds = [112201],
                    SelectType = EquipResonanceType.CharacterSkill
                });
            AssertEqual(20021038, ReadResponsePayload<EquipResonanceResponse>(
                harness.ReadPacket("ordinary shard forced-selection response"),
                nameof(EquipResonanceResponse)).Code,
                "ordinary item 29 cannot force a selected resonance");
            AssertEqual(414L, inventory.Items.Single(item => item.Id == 29).Count,
                "rejected ordinary forced selection preserves shards");
            AssertEqual(activeCountBeforeInvalidSelection, equip.ResonanceInfo.Count,
                "rejected ordinary forced selection preserves active resonance");
            AssertEqual(0, harness.Session.PendingEquipResonances.Count,
                "rejected ordinary forced selection creates no pending resonance");

            ValidateManualSelectedMemoryResonanceBehavior();

            EquipData relogin = MessagePackSerializer.Deserialize<EquipData>(
                MessagePackSerializer.Serialize(equip));
            _ = AscNet.Common.Database.Character.NormalizeEquipResonances(relogin);
            AssertEqual(2, relogin.ResonanceInfo.Count, "relogin preserves confirmed random resonance slots");
            const long resonancePersistenceUid = -8_800_076;
            FilterDefinition<AscNet.Common.Database.Character> resonanceFilter =
                Builders<AscNet.Common.Database.Character>.Filter.Eq(value => value.Uid, resonancePersistenceUid);
            AscNet.Common.Database.Character.collection.DeleteMany(resonanceFilter);
            try
            {
                harness.Session.PendingEquipResonances[(equip.Id, 1)] = new ResonanceInfo
                {
                    Slot = 1,
                    Type = EquipResonanceType.Attrib,
                    CharacterId = characterId,
                    TemplateId = 33,
                    UseItemId = 47
                };
                AssertEqual(0, equip.UnconfirmedResonanceInfo.Count,
                    "abandoned session result is absent from persisted character before logout");
                AscNet.Common.Database.Character persistedCharacter =
                    MongoDB.Bson.Serialization.BsonSerializer.Deserialize<AscNet.Common.Database.Character>(
                        character.ToBson());
                persistedCharacter.Id = ObjectId.GenerateNewId();
                persistedCharacter.Uid = resonancePersistenceUid;
                persistedCharacter.Equips = [relogin];
                AscNet.Common.Database.Character.collection.InsertOne(persistedCharacter);
                persistedCharacter.Save();
                AscNet.Common.Database.Character databaseReload =
                    AscNet.Common.Database.Character.FromUid(resonancePersistenceUid, harness.Session.player.GatherRewards);
                EquipData databaseEquip = databaseReload.Equips.Single(value => value.Id == relogin.Id);
                AssertIntegerList([1, 2], databaseEquip.ResonanceInfo.OrderBy(value => value.Slot)
                    .Select(value => (long)value.Slot).ToArray(), "Mongo re-login confirmed resonance slots");
                AssertEqual(0, databaseEquip.UnconfirmedResonanceInfo.Count,
                    "Mongo logout/relogin does not grant or replay abandoned session result");
                AssertEqual(2, databaseEquip.ResonanceInfo.Count,
                    "Mongo logout/relogin preserves only confirmed active results");
                harness.Session.PendingEquipResonances.Clear();
            }
            finally
            {
                AscNet.Common.Database.Character.collection.DeleteMany(resonanceFilter);
            }

            EquipData malformedExisting = new()
            {
                Id = 524,
                TemplateId = 3036007,
                Level = 45,
                Breakthrough = 4,
                CharacterId = 1191003,
                ResonanceInfo =
                [
                    new ResonanceInfo { Slot = 1, Type = EquipResonanceType.Attrib, CharacterId = 0, TemplateId = 33 }
                ],
                UnconfirmedResonanceInfo =
                [
                    new ResonanceInfo
                    {
                        Slot = 2,
                        Type = EquipResonanceType.CharacterSkill,
                        CharacterId = 1191003,
                        TemplateId = 119322
                    }
                ],
                AwakeSlotList = [2, 1, 2]
            };
            AscNet.Common.Database.Character migrationCharacter = new()
            {
                Id = ObjectId.GenerateNewId(),
                Uid = resonancePersistenceUid,
                Characters = [new CharacterData { Id = 1191003 }],
                Equips = [malformedExisting],
                Fashions = []
            };
            EquipData ambiguousUnequipped = MongoDB.Bson.Serialization.BsonSerializer.Deserialize<EquipData>(
                malformedExisting.ToBson());
            ambiguousUnequipped.Id++;
            ambiguousUnequipped.CharacterId = 0;
            ambiguousUnequipped.ResonanceInfo.Single(value => value.Slot == 1).CharacterId = 0;
            AscNet.Common.Database.Character ambiguousCharacter = new()
            {
                Characters = [new CharacterData { Id = 1191003 }],
                Equips = [ambiguousUnequipped],
                Fashions = []
            };
            _ = ambiguousCharacter.NormalizeEquipsForCurrentTables();
            AssertEqual(0, ambiguousUnequipped.ResonanceInfo.Single(value => value.Slot == 1).CharacterId,
                "unequipped legacy attribute binding remains unrepaired because carrier is ambiguous");

            AscNet.Common.Database.Character.collection.DeleteMany(resonanceFilter);
            try
            {
                AscNet.Common.Database.Character.collection.InsertOne(migrationCharacter);
                AscNet.Common.Database.Character firstMigrationReload =
                    AscNet.Common.Database.Character.FromUid(resonancePersistenceUid, []);
                EquipData migrated = firstMigrationReload.Equips.Single(value => value.Id == malformedExisting.Id);
                AssertIntegerList([1, 2], migrated.ResonanceInfo.OrderBy(value => value.Slot)
                    .Select(value => (long)value.Slot).ToArray(), "Mongo migrated awake resonance slots");
                AssertEqual(119322, migrated.ResonanceInfo.Single(value => value.Slot == 2).TemplateId,
                    "Mongo migration promotes accepted pending slot 2");
                AssertEqual(0, migrated.UnconfirmedResonanceInfo.Count,
                    "Mongo migration clears promoted pending slot");
                AssertIntegerList([1, 2], migrated.AwakeSlotList.Select(Convert.ToInt64).ToArray(),
                    "Mongo migration preserves BSON Int32 awake slots");
                AssertEqual(1191003, migrated.ResonanceInfo.Single(value => value.Slot == 1).CharacterId,
                    "Mongo migration repairs table-valid equipped attribute binding");
                AscNet.Common.Database.Character originalSessionCharacter = harness.Session.character;
                harness.Session.character = firstMigrationReload;
                Type accountModule = RequiredAscNetGameServerType("AscNet.GameServer.Handlers.AccountModule");
                MethodInfo buildNotifyLogin = RequiredMethod(
                    accountModule,
                    "BuildNotifyLogin",
                    BindingFlags.Static | BindingFlags.NonPublic,
                    [typeof(Session)]);
                NotifyLogin servedLogin = (NotifyLogin?)buildNotifyLogin.Invoke(null, [harness.Session])
                    ?? throw new InvalidDataException("AccountModule.BuildNotifyLogin returned nil.");
                harness.Session.character = originalSessionCharacter;
                JObject servedLoginJson = JObject.Parse(MessagePackSerializer.ConvertToJson(
                    MessagePackSerializer.Serialize(servedLogin)));
                JObject servedEquipJson = (JObject?)servedLoginJson["EquipList"]?
                    .Single(token => token["Id"]?.Value<uint>() == malformedExisting.Id)
                    ?? throw new InvalidDataException("Migrated equip missing from served NotifyLogin.");
                if (servedEquipJson["UnconfirmedResonanceInfo"] is not JArray { Count: 0 })
                {
                    throw new InvalidDataException(
                        "Served NotifyLogin must retain an empty UnconfirmedResonanceInfo field after migration.");
                }

                AscNet.Common.Database.Character secondMigrationReload =
                    AscNet.Common.Database.Character.FromUid(resonancePersistenceUid, []);
                EquipData secondMigrated = secondMigrationReload.Equips.Single(value => value.Id == malformedExisting.Id);
                AssertIntegerList([1, 2], secondMigrated.ResonanceInfo.OrderBy(value => value.Slot)
                    .Select(value => (long)value.Slot).ToArray(), "Mongo migration is idempotent");
                AssertEqual(0, secondMigrated.UnconfirmedResonanceInfo.Count,
                    "second Mongo reload leaves no resolved pending resonance");
            }
            finally
            {
                AscNet.Common.Database.Character.collection.DeleteMany(resonanceFilter);
            }


            inventory.Items.Add(new Item { Id = 3004, Count = 1 });
            InvokeRequestHandler(harness, nameof(EquipResonanceRequest), 16_085,
                new EquipResonanceRequest { UseItemId = 3004, EquipId = 2970, CharacterId = characterId, Slots = [2] });
            NotifyItemDataList configuredPush = ReadPushPayload<NotifyItemDataList>(
                harness, nameof(NotifyItemDataList), "configured memory resonance item push");
            AssertEqual(0L, configuredPush.ItemDataList.Single().Count, "table-backed resonance cost");
            _ = ReadResponsePayload<EquipResonanceResponse>(
                harness, 16_085, nameof(EquipResonanceResponse), "configured memory resonance", maxPacketsToRead: 8);
            InvokeRequestHandler(harness, nameof(EquipResonanceConfirmRequest), 16_086,
                new EquipResonanceConfirmRequest { EquipId = 2970, Slot = 2, IsUse = false });
            _ = ReadResponsePayload<EquipResonanceConfirmResponse>(
                harness, 16_086, nameof(EquipResonanceConfirmResponse), "discarded configured resonance", maxPacketsToRead: 8);

        }

        private static void ValidateManualSelectedMemoryResonanceBehavior()
        {
            const int characterId = 1261003;
            const int selectedLowerSkillId = 126323;
            const int upperPoolSkillId = 126316;
            const int selectItemId = 3005;
            const int testUid = 91_323;

            EquipResonanceTable resonanceConfig =
                TableReaderV2.Parse<EquipResonanceTable>().Single(value => value.Id == 3016036);
            EquipResonanceUseItemTable costConfig =
                TableReaderV2.Parse<EquipResonanceUseItemTable>().Single(value => value.Id == 3016036);
            int selectCost = costConfig.SelectSkillItemCount!.Value;
            AssertEqual(selectItemId, costConfig.SelectSkillItemId!.Value,
                "6-star Memory configured select material");
            int attributePoolId = resonanceConfig.AttribPoolId[0];
            int lowerAttributePoolId = resonanceConfig.AttribPoolId[1];
            List<AttribPoolTable> attributePools = TableReaderV2.Parse<AttribPoolTable>();
            AttribPoolTable selectedAttribute =
                attributePools.First(value => value.PoolId == attributePoolId);
            AttribPoolTable wrongPoolAttribute = attributePools.First(candidate =>
                candidate.PoolId != lowerAttributePoolId
                && !attributePools.Any(lower =>
                    lower.PoolId == lowerAttributePoolId && lower.Id == candidate.Id));

            EquipData equip = new()
            {
                Id = 91_323,
                TemplateId = 3016036,
                CharacterId = characterId,
                ResonanceInfo =
                [
                    new ResonanceInfo
                    {
                        Slot = 1,
                        Type = EquipResonanceType.CharacterSkill,
                        CharacterId = characterId,
                        TemplateId = upperPoolSkillId,
                        UseItemId = selectItemId
                    },
                    new ResonanceInfo
                    {
                        Slot = 2,
                        Type = EquipResonanceType.CharacterSkill,
                        CharacterId = characterId,
                        TemplateId = 126321,
                        UseItemId = selectItemId
                    }
                ]
            };
            AscNet.Common.Database.Character character = new()
            {
                Uid = testUid,
                Characters = [new CharacterData { Id = characterId }],
                Equips = [equip],
                Fashions = []
            };
            AscNet.Common.Database.Inventory inventory = new()
            {
                Uid = character.Uid,
                Items = [new Item { Id = selectItemId, Count = 10 }]
            };
            using LoopbackSessionHarness harness = new(character, inventory: inventory);

            InvokeRequestHandler(harness, nameof(EquipResonanceRequest), testUid,
                new EquipResonanceRequest
                {
                    UseItemId = selectItemId,
                    EquipId = Convert.ToInt32(equip.Id),
                    CharacterId = characterId,
                    Slots = [2],
                    SelectSkillIds = [selectedLowerSkillId],
                    SelectType = EquipResonanceType.CharacterSkill
                });
            NotifyItemDataList characterItemPush = ReadPushPayload<NotifyItemDataList>(
                harness, nameof(NotifyItemDataList), "manual character-skill item push");
            AssertEqual(10L - selectCost, characterItemPush.ItemDataList.Single().Count,
                "manual character-skill configured select cost");
            EquipResonanceResponse characterResponse = ReadResponsePayload<EquipResonanceResponse>(
                harness, testUid, nameof(EquipResonanceResponse), "manual character-skill response", maxPacketsToRead: 8);
            ResonanceInfo selectedCharacterSkill = characterResponse.ResonanceDatas.Single();
            AssertEqual(2, selectedCharacterSkill.Slot, "manual lower character-skill response slot");
            AssertEqual((int)EquipResonanceType.CharacterSkill, (int)selectedCharacterSkill.Type,
                "manual lower character-skill response type");
            AssertEqual(selectedLowerSkillId, selectedCharacterSkill.TemplateId,
                "manual lower character-skill exact response id");
            AssertEqual(characterId, selectedCharacterSkill.CharacterId,
                "manual lower character-skill response character");
            AssertEqual(upperPoolSkillId, equip.ResonanceInfo.Single(value => value.Slot == 1).TemplateId,
                "manual lower selection preserves upper slot");
            AssertEqual(126321, equip.ResonanceInfo.Single(value => value.Slot == 2).TemplateId,
                "manual reroll leaves active lower slot unchanged before confirm");
            AssertEqual(selectedLowerSkillId,
                harness.Session.PendingEquipResonances.Single().Value.TemplateId,
                "manual reroll stores exact lower selection pending confirmation");

            InvokeRequestHandler(harness, nameof(EquipResonanceConfirmRequest), testUid,
                new EquipResonanceConfirmRequest { EquipId = Convert.ToInt32(equip.Id), Slot = 2, IsUse = true });
            AssertEqual(0, ReadResponsePayload<EquipResonanceConfirmResponse>(
                harness, testUid, nameof(EquipResonanceConfirmResponse),
                "manual lower character-skill confirm", maxPacketsToRead: 8).Code, "manual lower character-skill confirm code");
            AssertEqual(selectedLowerSkillId, equip.ResonanceInfo.Single(value => value.Slot == 2).TemplateId,
                "manual lower character-skill commits on confirm");
            AssertEqual(0, harness.Session.PendingEquipResonances.Count,
                "manual lower character-skill confirm clears pending");

            equip.ResonanceInfo.RemoveAll(value => value.Slot == 1);
            InvokeRequestHandler(harness, nameof(EquipResonanceRequest), testUid,
                new EquipResonanceRequest
                {
                    UseItemId = selectItemId,
                    EquipId = Convert.ToInt32(equip.Id),
                    CharacterId = characterId,
                    Slots = [1],
                    SelectSkillIds = [selectedAttribute.Id],
                    SelectType = EquipResonanceType.Attrib
                });
            NotifyItemDataList attributeItemPush = ReadPushPayload<NotifyItemDataList>(
                harness, nameof(NotifyItemDataList), "manual attribute item push");
            AssertEqual(10L - selectCost * 2, attributeItemPush.ItemDataList.Single().Count,
                "manual attribute configured select cost");
            ResonanceInfo selectedAttributeResult = ReadResponsePayload<EquipResonanceResponse>(
                harness, testUid, nameof(EquipResonanceResponse), "manual attribute response", maxPacketsToRead: 8)
                .ResonanceDatas.Single();
            AssertEqual(1, selectedAttributeResult.Slot, "manual attribute response slot");
            AssertEqual((int)EquipResonanceType.Attrib, (int)selectedAttributeResult.Type,
                "manual attribute response type");
            AssertEqual(selectedAttribute.Id, selectedAttributeResult.TemplateId,
                "manual attribute exact response id");
            AssertEqual(selectedAttribute.Id, equip.ResonanceInfo.Single(value => value.Slot == 1).TemplateId,
                "manual selected attribute commits into empty slot");
            AssertEqual(0, harness.Session.PendingEquipResonances.Count,
                "manual selected attribute in empty slot is not pending");

            long materialBeforeInvalid = inventory.Items.Single(value => value.Id == selectItemId).Count;
            int activeLowerBeforeInvalid = equip.ResonanceInfo.Single(value => value.Slot == 2).TemplateId;
            foreach (EquipResonanceRequest invalid in new[]
            {
                new EquipResonanceRequest
                {
                    UseItemId = selectItemId, EquipId = Convert.ToInt32(equip.Id), CharacterId = characterId,
                    Slots = [], SelectSkillIds = [selectedLowerSkillId],
                    SelectType = EquipResonanceType.CharacterSkill
                },
                new EquipResonanceRequest
                {
                    UseItemId = selectItemId, EquipId = Convert.ToInt32(equip.Id), CharacterId = characterId,
                    Slots = [2, 1], SelectSkillIds = [selectedLowerSkillId],
                    SelectType = EquipResonanceType.CharacterSkill
                },
                new EquipResonanceRequest
                {
                    UseItemId = selectItemId, EquipId = Convert.ToInt32(equip.Id), CharacterId = characterId,
                    Slots = [2], SelectSkillIds = [], SelectType = EquipResonanceType.CharacterSkill
                },
                new EquipResonanceRequest
                {
                    UseItemId = selectItemId, EquipId = Convert.ToInt32(equip.Id), CharacterId = characterId,
                    Slots = [2], SelectSkillIds = [selectedLowerSkillId, 126321],
                    SelectType = EquipResonanceType.CharacterSkill
                },
                new EquipResonanceRequest
                {
                    UseItemId = selectItemId, EquipId = Convert.ToInt32(equip.Id), CharacterId = characterId,
                    Slots = [2], SelectSkillIds = [selectedLowerSkillId],
                    SelectType = EquipResonanceType.WeaponSkill
                },
                new EquipResonanceRequest
                {
                    UseItemId = selectItemId, EquipId = Convert.ToInt32(equip.Id), CharacterId = characterId,
                    Slots = [2], SelectSkillIds = [upperPoolSkillId],
                    SelectType = EquipResonanceType.CharacterSkill
                },
                new EquipResonanceRequest
                {
                    UseItemId = selectItemId, EquipId = Convert.ToInt32(equip.Id), CharacterId = characterId,
                    Slots = [2], SelectSkillIds = [wrongPoolAttribute.Id],
                    SelectType = EquipResonanceType.Attrib
                },
                new EquipResonanceRequest
                {
                    UseItemId = selectItemId, EquipId = Convert.ToInt32(equip.Id), CharacterId = 1261004,
                    Slots = [2], SelectSkillIds = [selectedLowerSkillId],
                    SelectType = EquipResonanceType.CharacterSkill
                },
                new EquipResonanceRequest
                {
                    UseItemId = 3004, EquipId = Convert.ToInt32(equip.Id), CharacterId = characterId,
                    Slots = [2], SelectSkillIds = [selectedLowerSkillId],
                    SelectType = EquipResonanceType.CharacterSkill
                }
            })
            {
                InvokeRequestHandler(harness, nameof(EquipResonanceRequest), testUid, invalid);
                AssertEqual(20021038, ReadResponsePayload<EquipResonanceResponse>(
                    harness.ReadPacket("malformed manual selection response"),
                    nameof(EquipResonanceResponse)).Code, "malformed manual selection parameter error");
                AssertEqual(materialBeforeInvalid,
                    inventory.Items.Single(value => value.Id == selectItemId).Count,
                    "malformed manual selection preserves select material");
                AssertEqual(activeLowerBeforeInvalid,
                    equip.ResonanceInfo.Single(value => value.Slot == 2).TemplateId,
                    "malformed manual selection preserves active lower resonance");
                AssertEqual(0, harness.Session.PendingEquipResonances.Count,
                    "malformed manual selection creates no pending state");
            }

            InvokeRequestHandler(harness, nameof(EquipResonanceRequest), testUid,
                new EquipResonanceRequest
                {
                    UseItemId = selectItemId,
                    EquipId = Convert.ToInt32(equip.Id),
                    CharacterId = characterId,
                    Slots = [2],
                    SelectSkillIds = null,
                    SelectType = EquipResonanceType.CharacterSkill
                });
            AssertEqual(20021038, ReadResponsePayload<EquipResonanceResponse>(
                harness.ReadPacket("select material without selection response"),
                nameof(EquipResonanceResponse)).Code,
                "select material without valid selection parameter error");
            AssertEqual(materialBeforeInvalid, inventory.Items.Single(value => value.Id == selectItemId).Count,
                "select material without selection preserves material");
        }

        private static void ValidateEquipAwakeBehavior()
        {
            EquipAwakeRequest capturedRequest = MessagePackSerializer.Deserialize<EquipAwakeRequest>(
                MessagePackSerializer.Serialize(new EquipAwakeRequest { CostType = 2, Slot = 1, EquipId = 1607 }));
            AssertEqual(2, capturedRequest.CostType, "EquipAwakeRequest captured CostType");
            AssertEqual(1, capturedRequest.Slot, "EquipAwakeRequest captured Slot");
            AssertEqual(1607, capturedRequest.EquipId, "EquipAwakeRequest captured EquipId");

            EquipData equip = new()
            {
                Id = 1607,
                TemplateId = 3036008,
                Level = 45,
                Breakthrough = 4,
                ResonanceInfo = [new ResonanceInfo { Slot = 1 }],
                AwakeSlotList = []
            };
            AscNet.Common.Database.Character character = new()
            {
                Uid = 16_072,
                Characters = [],
                Equips = [equip],
                Fashions = []
            };
            AscNet.Common.Database.Inventory inventory = new()
            {
                Uid = character.Uid,
                Items =
                [
                    new Item { Id = Inventory.Coin, Count = 100_000 },
                    new Item { Id = 70001, Count = 8_599 },
                    new Item { Id = 70002, Count = 1_933 }
                ]
            };
            using LoopbackSessionHarness harness = new(character, inventory: inventory);

            InvokeRequestHandler(harness, nameof(EquipAwakeRequest), 16_072, capturedRequest);
            NotifyItemDataList itemPush = ReadPushPayload<NotifyItemDataList>(
                harness, nameof(NotifyItemDataList), "EquipAwakeRequest item push", maxPacketsToRead: 8);
            AssertEqual(50_000L, itemPush.ItemDataList.Single(item => item.Id == Inventory.Coin).Count, "EquipAwakeRequest coin balance");
            AssertEqual(8_119L, itemPush.ItemDataList.Single(item => item.Id == 70001).Count, "EquipAwakeRequest alpha balance");
            AssertEqual(1_853L, itemPush.ItemDataList.Single(item => item.Id == 70002).Count, "EquipAwakeRequest beta balance");
            EquipAwakeResponse response = ReadResponsePayload<EquipAwakeResponse>(
                harness, 16_072, nameof(EquipAwakeResponse), "EquipAwakeResponse", maxPacketsToRead: 8);
            AssertEqual(0, response.Code, "EquipAwakeResponse captured response code");
            AssertIntegerList([1], equip.AwakeSlotList.Select(Convert.ToInt64).ToArray(), "EquipAwakeRequest awake slots");

            EquipData persisted = MessagePackSerializer.Deserialize<EquipData>(MessagePackSerializer.Serialize(equip));
            AssertIntegerList([1], persisted.AwakeSlotList.Select(Convert.ToInt64).ToArray(), "EquipAwakeRequest persisted awake slots");

            InvokeRequestHandler(harness, nameof(EquipAwakeRequest), 16_073, capturedRequest);
            AssertEqual(0, ReadResponsePayload<EquipAwakeResponse>(
                harness.ReadPacket("duplicate EquipAwakeResponse"), nameof(EquipAwakeResponse)).Code,
                "duplicate EquipAwakeResponse code");
            AssertEqual(8_119L, inventory.Items.Single(item => item.Id == 70001).Count, "duplicate EquipAwakeRequest does not consume");

            InvokeRequestHandler(harness, nameof(EquipAwakeRequest), 16_074,
                new EquipAwakeRequest { CostType = 2, Slot = 3, EquipId = 1607 });
            AssertEqual(20021038, ReadResponsePayload<EquipAwakeResponse>(
                harness.ReadPacket("invalid-slot EquipAwakeResponse"), nameof(EquipAwakeResponse)).Code,
                "invalid-slot EquipAwakeResponse code");
            InvokeRequestHandler(harness, nameof(EquipAwakeRequest), 16_075,
                new EquipAwakeRequest { CostType = 2, Slot = 1, EquipId = 999999 });
            AssertEqual(20021012, ReadResponsePayload<EquipAwakeResponse>(
                harness.ReadPacket("missing-equip EquipAwakeResponse"), nameof(EquipAwakeResponse)).Code,
                "missing-equip EquipAwakeResponse code");
            EquipData insufficientEquip = new()
            {
                Id = 1608,
                TemplateId = 3036008,
                Level = 45,
                Breakthrough = 4,
                ResonanceInfo = [new ResonanceInfo { Slot = 1 }],
                AwakeSlotList = []
            };
            character.Equips.Add(insufficientEquip);
            inventory.Items.Single(item => item.Id == 70001).Count = 39;
            InvokeRequestHandler(harness, nameof(EquipAwakeRequest), 16_076,
                new EquipAwakeRequest { CostType = 2, Slot = 1, EquipId = 1608 });
            AssertEqual(20012004, ReadResponsePayload<EquipAwakeResponse>(
                harness.ReadPacket("insufficient-alpha EquipAwakeResponse"), nameof(EquipAwakeResponse)).Code,
                "insufficient-alpha EquipAwakeResponse code");
            AssertEqual(50_000L, inventory.Items.Single(item => item.Id == Inventory.Coin).Count,
                "insufficient-alpha awake coin unchanged");
            AssertEqual(1_853L, inventory.Items.Single(item => item.Id == 70002).Count,
                "insufficient-alpha awake beta unchanged");
            AssertEqual(0, insufficientEquip.AwakeSlotList.Count,
                "insufficient-alpha awake state unchanged");
        }

        private static void ValidateEquipQuickAwakeBehavior()
        {
            EquipQuickAwakeRequest captured = MessagePackSerializer.Deserialize<EquipQuickAwakeRequest>(
                MessagePackSerializer.Serialize(new EquipQuickAwakeRequest
                {
                    EquipQuickAwakeInfos =
                    [
                        new EquipQuickAwakeInfo { EquipId = 1837, Slots = [1, 2] }
                    ]
                }));
            AssertEqual(1, captured.EquipQuickAwakeInfos.Count, "EquipQuickAwakeRequest info count");
            AssertEqual(1837, captured.EquipQuickAwakeInfos[0].EquipId, "EquipQuickAwakeRequest EquipId");
            AssertIntegerList([1, 2], captured.EquipQuickAwakeInfos[0].Slots.Select(Convert.ToInt64).ToArray(),
                "EquipQuickAwakeRequest captured slots");
            JObject requestJson = JObject.Parse(MessagePackSerializer.ConvertToJson(
                MessagePackSerializer.Serialize(captured)));
            AssertIntegerList([1, 2], requestJson["EquipQuickAwakeInfos"]![0]!["Slots"]!
                    .Select(value => value.Value<long>()).ToArray(),
                "EquipQuickAwakeRequest serialized slot order");
            JObject responseJson = JObject.Parse(MessagePackSerializer.ConvertToJson(
                MessagePackSerializer.Serialize(new EquipQuickAwakeResponse())));
            AssertEqual(1, responseJson.Properties().Count(), "EquipQuickAwakeResponse field count");
            AssertEqual(0, responseJson["Code"]!.Value<int>(), "EquipQuickAwakeResponse Code field");

            static EquipData AwakeCandidate(uint id, uint templateId = 3036008)
            {
                return new EquipData
                {
                    Id = id,
                    TemplateId = templateId,
                    Level = 45,
                    Breakthrough = 4,
                    ResonanceInfo = [new ResonanceInfo { Slot = 1 }, new ResonanceInfo { Slot = 2 }],
                    AwakeSlotList = []
                };
            }

            EquipData capturedEquip = AwakeCandidate(1837);
            AscNet.Common.Database.Character capturedCharacter = new()
            {
                Uid = 18_370,
                Characters = [],
                Equips = [capturedEquip],
                Fashions = []
            };
            AscNet.Common.Database.Inventory capturedInventory = new()
            {
                Uid = capturedCharacter.Uid,
                Items =
                [
                    new Item { Id = Inventory.Coin, Count = 200_000 },
                    new Item { Id = 70001, Count = 2_000 },
                    new Item { Id = 70002, Count = 1_000 }
                ]
            };
            using (LoopbackSessionHarness harness = new(capturedCharacter, inventory: capturedInventory))
            {
                InvokeRequestHandler(harness, nameof(EquipQuickAwakeRequest), 18_370, captured);
                NotifyItemDataList push = ReadPushPayload<NotifyItemDataList>(
                    harness, nameof(NotifyItemDataList), "captured EquipQuickAwakeRequest item push", maxPacketsToRead: 8);
                AssertIntegerList([Inventory.Coin, 70002, 70001],
                    push.ItemDataList.Select(item => (long)item.Id).ToArray(),
                    "captured quick awake item push order");
                AssertEqual(100_000L, push.ItemDataList.Single(item => item.Id == Inventory.Coin).Count,
                    "quick awake multiplied coin cost");
                AssertEqual(1_040L, push.ItemDataList.Single(item => item.Id == 70001).Count,
                    "quick awake multiplied alpha cost");
                AssertEqual(840L, push.ItemDataList.Single(item => item.Id == 70002).Count,
                    "quick awake multiplied beta cost");
                AssertEqual(0, ReadResponsePayload<EquipQuickAwakeResponse>(
                    harness, 18_370, nameof(EquipQuickAwakeResponse), "captured EquipQuickAwakeResponse", maxPacketsToRead: 8).Code,
                    "captured EquipQuickAwakeResponse code");
                AssertIntegerList([1, 2], capturedEquip.AwakeSlotList.Select(Convert.ToInt64).ToArray(),
                    "quick awake slot persistence");
                InvokeRequestHandler(harness, nameof(EquipQuickAwakeRequest), 18_371, captured);
                AssertEqual(0, ReadResponsePayload<EquipQuickAwakeResponse>(
                    harness.ReadPacket("idempotent EquipQuickAwakeResponse"), nameof(EquipQuickAwakeResponse)).Code,
                    "idempotent EquipQuickAwakeResponse code");
                AssertEqual(1_040L, capturedInventory.Items.Single(item => item.Id == 70001).Count,
                    "idempotent quick awake does not consume");
            }

            EquipData first = AwakeCandidate(1841);
            EquipData second = AwakeCandidate(1842);
            AscNet.Common.Database.Character multipleCharacter = new()
            {
                Uid = 18_410,
                Characters = [],
                Equips = [first, second],
                Fashions = []
            };
            AscNet.Common.Database.Inventory multipleInventory = new()
            {
                Uid = multipleCharacter.Uid,
                Items =
                [
                    new Item { Id = Inventory.Coin, Count = 100_000 },
                    new Item { Id = 70001, Count = 960 },
                    new Item { Id = 70002, Count = 160 }
                ]
            };
            using (LoopbackSessionHarness harness = new(multipleCharacter, inventory: multipleInventory))
            {
                InvokeRequestHandler(harness, nameof(EquipQuickAwakeRequest), 18_410,
                    new EquipQuickAwakeRequest
                    {
                        EquipQuickAwakeInfos =
                        [
                            new EquipQuickAwakeInfo { EquipId = 1841, Slots = [1] },
                            new EquipQuickAwakeInfo { EquipId = 1842, Slots = [2] }
                        ]
                    });
                _ = ReadPushPayload<NotifyItemDataList>(
                    harness, nameof(NotifyItemDataList), "multiple EquipQuickAwakeRequest item push", maxPacketsToRead: 8);
                AssertEqual(0, ReadResponsePayload<EquipQuickAwakeResponse>(
                    harness, 18_410, nameof(EquipQuickAwakeResponse), "multiple EquipQuickAwakeResponse", maxPacketsToRead: 8).Code,
                    "multiple EquipQuickAwakeResponse code");
                AssertIntegerList([1], first.AwakeSlotList.Select(Convert.ToInt64).ToArray(),
                    "multiple quick awake first equip");
                AssertIntegerList([2], second.AwakeSlotList.Select(Convert.ToInt64).ToArray(),
                    "multiple quick awake second equip");
                AssertEqual(0L, multipleInventory.Items.Single(item => item.Id == Inventory.Coin).Count,
                    "multiple quick awake total coin");
            }

            EquipData atomicEquip = AwakeCandidate(1851);
            EquipData nonMemory = AwakeCandidate(1852, 2016001);
            AscNet.Common.Database.Character invalidCharacter = new()
            {
                Uid = 18_510,
                Characters = [],
                Equips = [atomicEquip, nonMemory],
                Fashions = []
            };
            AscNet.Common.Database.Inventory invalidInventory = new()
            {
                Uid = invalidCharacter.Uid,
                Items =
                [
                    new Item { Id = Inventory.Coin, Count = 500_000 },
                    new Item { Id = 70001, Count = 5_000 },
                    new Item { Id = 70002, Count = 1_000 }
                ]
            };
            using (LoopbackSessionHarness harness = new(invalidCharacter, inventory: invalidInventory))
            {
                InvokeRequestHandler(harness, nameof(EquipQuickAwakeRequest), 18_511,
                    new EquipQuickAwakeRequest
                    {
                        EquipQuickAwakeInfos =
                        [
                            new EquipQuickAwakeInfo { EquipId = 1851, Slots = [1, 1] }
                        ]
                    });
                AssertEqual(20021038, ReadResponsePayload<EquipQuickAwakeResponse>(
                    harness.ReadPacket("duplicate quick awake"), nameof(EquipQuickAwakeResponse)).Code,
                    "duplicate quick awake code");
                AssertEqual(0, atomicEquip.AwakeSlotList.Count, "duplicate quick awake is atomic");
                AssertEqual(500_000L, invalidInventory.Items.Single(item => item.Id == Inventory.Coin).Count,
                    "duplicate quick awake leaves inventory");

                InvokeRequestHandler(harness, nameof(EquipQuickAwakeRequest), 18_512,
                    new EquipQuickAwakeRequest
                    {
                        EquipQuickAwakeInfos =
                        [
                            new EquipQuickAwakeInfo { EquipId = 1851, Slots = [1] },
                            new EquipQuickAwakeInfo { EquipId = 1852, Slots = [1] }
                        ]
                    });
                AssertEqual(20021038, ReadResponsePayload<EquipQuickAwakeResponse>(
                    harness.ReadPacket("non-memory quick awake"), nameof(EquipQuickAwakeResponse)).Code,
                    "non-memory quick awake code");
                AssertEqual(0, atomicEquip.AwakeSlotList.Count, "non-memory batch is atomic");

                invalidInventory.Items.Single(item => item.Id == 70002).Count = 79;
                InvokeRequestHandler(harness, nameof(EquipQuickAwakeRequest), 18_513,
                    new EquipQuickAwakeRequest
                    {
                        EquipQuickAwakeInfos =
                        [
                            new EquipQuickAwakeInfo { EquipId = 1851, Slots = [1] }
                        ]
                    });
                AssertEqual(20012004, ReadResponsePayload<EquipQuickAwakeResponse>(
                    harness.ReadPacket("insufficient quick awake"), nameof(EquipQuickAwakeResponse)).Code,
                    "insufficient quick awake code");
                AssertEqual(0, atomicEquip.AwakeSlotList.Count, "insufficient quick awake is atomic");
                AssertEqual(500_000L, invalidInventory.Items.Single(item => item.Id == Inventory.Coin).Count,
                    "insufficient quick awake leaves inventory");
            }
        }

        private static void ValidateEquipResonanceSelectionAndSwapBehavior()
        {
            const uint equipUid = 1607;
            const uint equipTemplateId = 2016001;
            const int materialId = 3002;
            const int firstSelectedSkillId = 102;
            const int swappedSkillId = 101;
            const int characterId = 1021007;
            EquipData equip = new()
            {
                Id = equipUid,
                TemplateId = equipTemplateId,
                Level = 1,
                ResonanceInfo =
                [
                    new ResonanceInfo { Slot = 1, Type = EquipResonanceType.CharacterSkill, CharacterId = 1341002, TemplateId = 132201 },
                    new ResonanceInfo { Slot = 2, Type = EquipResonanceType.CharacterSkill, CharacterId = 1341002, TemplateId = 132206 },
                    new ResonanceInfo { Slot = 3, Type = EquipResonanceType.CharacterSkill, CharacterId = 1341002, TemplateId = 132211 }
                ],
                UnconfirmedResonanceInfo =
                [
                    new ResonanceInfo { Slot = 3, Type = EquipResonanceType.CharacterSkill, CharacterId = 1341002, TemplateId = 132216 }
                ],
                AwakeSlotList = []
            };
            EquipData persistedBrokenEquip = MessagePackSerializer.Deserialize<EquipData>(
                MessagePackSerializer.Serialize(equip));
            if (!AscNet.Common.Database.Character.NormalizeEquipResonances(persistedBrokenEquip)
                || persistedBrokenEquip.ResonanceInfo.Count != 0
                || persistedBrokenEquip.UnconfirmedResonanceInfo.Count != 0)
            {
                throw new InvalidDataException("Persisted weapon CharacterSkill resonance records were not removed.");
            }
            EquipData validMemoryEquip = new()
            {
                TemplateId = 3015001,
                ResonanceInfo =
                [
                    new ResonanceInfo
                    {
                        Slot = 1,
                        Type = EquipResonanceType.CharacterSkill,
                        CharacterId = 1341002,
                        TemplateId = 132201
                    }
                ],
                UnconfirmedResonanceInfo = []
            };
            if (AscNet.Common.Database.Character.NormalizeEquipResonances(validMemoryEquip)
                || validMemoryEquip.ResonanceInfo is not [{ TemplateId: 132201 }])
            {
                throw new InvalidDataException("Valid non-weapon CharacterSkill resonance was removed.");
            }
            AscNet.Common.Database.Character character = new()
            {
                Uid = 1607,
                Characters = [],
                Equips = [equip],
                Fashions = []
            };
            AscNet.Common.Database.Inventory inventory = new()
            {
                Uid = character.Uid,
                Items =
                [
                    new Item
                    {
                        Id = materialId,
                        Count = 2,
                        CreateTime = 1,
                        RefreshTime = 1
                    }
                ]
            };

            using LoopbackSessionHarness harness = new(character, inventory: inventory);
            EquipResonanceRequest initialRequest = new()
            {
                EquipId = (int)equipUid,
                Slots = [3],
                UseItemId = materialId,
                SelectSkillIds = [firstSelectedSkillId],
                SelectType = EquipResonanceType.WeaponSkill,
                CharacterId = characterId
            };
            GetRegisteredRequestHandler(nameof(EquipResonanceRequest)).Invoke(
                harness.Session,
                new Packet.Request
                {
                    Id = 16_071,
                    Name = nameof(EquipResonanceRequest),
                    Content = MessagePackSerializer.Serialize(initialRequest)
                });

            Packet initialPushPacket = harness.ReadPacket("EquipResonanceRequest material push");
            AssertEqual(Packet.ContentType.Push, initialPushPacket.Type, "EquipResonanceRequest material push type");
            EquipResonanceResponse initialResponse = (EquipResonanceResponse)ReadResponsePayload(
                harness, 16_071, nameof(EquipResonanceResponse),
                "EquipResonanceRequest selected response", typeof(EquipResonanceResponse), maxPacketsToRead: 8);
            AssertEqual(0, initialResponse.Code, "EquipResonanceRequest selected response code");
            ResonanceInfo initialResonance = initialResponse.ResonanceDatas.Single();
            AssertEqual(firstSelectedSkillId, initialResonance.TemplateId, "EquipResonanceRequest selected skill");
            AssertEqual((int)EquipResonanceType.WeaponSkill, (int)initialResonance.Type, "EquipResonanceRequest retail SelectType");
            AssertEqual(characterId, initialResonance.CharacterId, "EquipResonanceRequest retail CharacterId");
            AssertEqual(firstSelectedSkillId, equip.ResonanceInfo.Single().TemplateId, "EquipResonanceRequest immediately activates selected skill");
            AssertEqual(0, equip.UnconfirmedResonanceInfo.Count, "EquipResonanceRequest selected flow has no confirmation state");
            AssertEqual(1L, inventory.Items.Single(item => item.Id == materialId).Count, "EquipResonanceRequest material consumption");

            EquipResonanceRequest swapRequest = new()
            {
                EquipId = (int)equipUid,
                Slots = [3],
                SelectSkillIds = [swappedSkillId],
                SelectType = EquipResonanceType.WeaponSkill,
                CharacterId = characterId
            };
            GetRegisteredRequestHandler(nameof(EquipResonanceRequest)).Invoke(
                harness.Session,
                new Packet.Request
                {
                    Id = 16_073,
                    Name = nameof(EquipResonanceRequest),
                    Content = MessagePackSerializer.Serialize(swapRequest)
                });
            EquipResonanceResponse swapResponse = (EquipResonanceResponse)ReadResponsePayload(
                harness, 16_073, nameof(EquipResonanceResponse),
                "EquipResonanceRequest swap response", typeof(EquipResonanceResponse), maxPacketsToRead: 8);
            ResonanceInfo swappedResonance = swapResponse.ResonanceDatas.Single();
            AssertEqual(0, swapResponse.Code, "EquipResonanceRequest swap response code");
            AssertEqual(swappedSkillId, swappedResonance.TemplateId, "EquipResonanceRequest exact swapped skill");
            AssertEqual((int)EquipResonanceType.WeaponSkill, (int)swappedResonance.Type, "EquipResonanceRequest swap preserves retail SelectType");
            AssertEqual(characterId, swappedResonance.CharacterId, "EquipResonanceRequest swap preserves retail CharacterId");
            AssertEqual(swappedSkillId, equip.ResonanceInfo.Single().TemplateId, "EquipResonanceRequest immediately activates swapped skill");
            AssertEqual(0, equip.UnconfirmedResonanceInfo.Count, "EquipResonanceRequest swap has no confirmation state");
            AssertEqual(1L, inventory.Items.Single(item => item.Id == materialId).Count, "EquipResonanceRequest swap does not consume material");
        }

        private static void ValidateWeaponResonanceMaterialBehavior()
        {
            using MongoCollectionOverride collections = MongoCollectionOverride.InstallForDailySignInCompatibility(
                out _, out RecordingMongoCollectionProxy<AscNet.Common.Database.Character> characterCollection,
                out RecordingMongoCollectionProxy<AscNet.Common.Database.Inventory> inventoryCollection);
            EquipTable targetRow = TableReaderV2.Parse<EquipTable>().Single(row => row.Id == 2016001);
            List<EquipTable> spareRows = TableReaderV2.Parse<EquipTable>()
                .Where(row => row.Site == 0 && row.Star == targetRow.Star && row.Type != targetRow.Type)
                .GroupBy(row => row.Type).Take(2).Select(group => group.First()).ToList();
            AssertEqual(2, spareRows.Count, "weapon material distinct eligible weapon types");
            EquipData target = new() { Id = 92_001, TemplateId = (uint)targetRow.Id };
            List<EquipData> spares = spareRows.Select((row, index) =>
                new EquipData { Id = (uint)(92_002 + index), TemplateId = (uint)row.Id }).ToList();
            AscNet.Common.Database.Character character = new()
            {
                Uid = 92_001, Characters = [new CharacterData { Id = 1021007 }],
                Equips = [target, .. spares], Fashions = []
            };
            AscNet.Common.Database.Player player = CreateDrawCompatibilityPlayer(character.Uid);
            AscNet.Common.Database.Inventory inventory = CreateDrawCompatibilityInventory(character.Uid,
                [new Item { Id = 3002, Count = 7, CreateTime = 1, RefreshTime = 1 }]);
            using LoopbackSessionHarness harness = new(character, player, inventory);
            string originalInventory = Convert.ToHexString(inventory.ToBson());

            // A wire map also runs against the old DTO, which silently discarded UseEquipId.
            Dictionary<string, object> Request(uint sourceId, int slot = 1, int itemId = 0) => new()
            {
                ["EquipId"] = (int)target.Id, ["UseEquipId"] = (int)sourceId,
                ["UseItemId"] = itemId, ["Slots"] = new[] { slot },
                ["SelectType"] = (int)EquipResonanceType.WeaponSkill,
                ["SelectSkillIds"] = new[] { slot == 1 ? 102 : 101 }, ["CharacterId"] = 1021007
            };
            void Reject(string name, Dictionary<string, object> request)
            {
                string before = Convert.ToHexString(character.ToBson());
                InvokeRegisteredRequestHandler(nameof(EquipResonanceRequest), harness.Session, 16_110, request);
                EquipResonanceResponse response = ReadResponsePayload<EquipResonanceResponse>(
                    harness.ReadPacket(name), nameof(EquipResonanceResponse));
                AssertEqual(true, response.Code != 0, $"{name} rejected");
                AssertEqual(before, Convert.ToHexString(character.ToBson()), $"{name} preserves equipment");
                AssertEqual(originalInventory, Convert.ToHexString(inventory.ToBson()), $"{name} preserves items");
                if (harness.TryReadAvailablePacket(name, out Packet unexpected))
                    throw new InvalidDataException($"{name} emitted unexpected {unexpected.Type} packet.");
            }

            Reject("self weapon material", Request(target.Id));
            spares[0].IsLock = true;
            Reject("locked weapon material", Request(spares[0].Id));
            spares[0].IsLock = false;
            spares[0].CharacterId = 1021007;
            Reject("equipped weapon material", Request(spares[0].Id));
            spares[0].CharacterId = 0;
            player.TeamPrefabs =
            [
                new TeamPrefabData
                {
                    EquipData = new()
                    {
                        [1] = new TeamPrefabEquipData
                        {
                            EquipDataDict = new() { [0] = new TeamPrefabEquipEntry { EquipId = spares[0].Id } }
                        }
                    }
                }
            ];
            Reject("prefab weapon material", Request(spares[0].Id));
            player.TeamPrefabs = [];
            AssertEqual(0, characterCollection.ReplaceOneCalls, "ineligible material never saves equipment");

            characterCollection.ThrowOnReplaceOne = true;
            try
            {
                Reject("weapon material persistence failure", Request(spares[0].Id));
            }
            finally
            {
                characterCollection.ThrowOnReplaceOne = false;
            }

            for (int index = 0; index < spares.Count; index++)
            {
                EquipData source = spares[index];
                int slot = index + 1;
                InvokeRegisteredRequestHandler(nameof(EquipResonanceRequest), harness.Session,
                    16_111 + index, Request(source.Id, slot));
                NotifyEquipDataList deletion = ReadPushPayload<NotifyEquipDataList>(
                    harness, nameof(NotifyEquipDataList), "weapon material deletion", maxPacketsToRead: 8);
                AssertIntegerList([source.Id], deletion.DeletedEquipIdList.Select(Convert.ToInt64).ToArray(),
                    "weapon material client deletion");
                EquipResonanceResponse response = ReadResponsePayload<EquipResonanceResponse>(
                    harness, 16_111 + index, nameof(EquipResonanceResponse),
                    "weapon material success", maxPacketsToRead: 8);
                AssertEqual(0, response.Code, "weapon material success code");
                ResonanceInfo applied = response.ResonanceDatas.Single();
                AssertEqual(slot, applied.Slot, "weapon material selected slot");
                AssertEqual(slot == 1 ? 102 : 101, applied.TemplateId, "weapon material selected skill");
                AssertEqual(true, applied.IsUseEquip, "weapon material response marks equipment consumption");
                AssertEqual(0, applied.UseItemId, "weapon material response has no consumable");
                AssertEqual(1021007, applied.CharacterId, "weapon material selected character");
                AscNet.Common.Database.Character reloaded =
                    MongoDB.Bson.Serialization.BsonSerializer.Deserialize<AscNet.Common.Database.Character>(
                        (characterCollection.LastReplacement
                            ?? throw new InvalidDataException("Weapon material change was not saved.")).ToBson());
                AssertEqual(false, reloaded.Equips.Any(equip => equip.Id == source.Id),
                    "consumed weapon absent after saved BSON reload");
                EquipData savedTarget = reloaded.Equips.Single(equip => equip.Id == target.Id);
                AssertEqual(slot, savedTarget.ResonanceInfo.Count, "saved target retains all purchased slots");
                ResonanceInfo saved = savedTarget.ResonanceInfo.Single(value => value.Slot == slot);
                AssertEqual(slot == 1 ? 102 : 101, saved.TemplateId, "saved target selected skill");
                AssertEqual(true, saved.IsUseEquip, "saved target retains weapon material mode");
                AssertEqual(originalInventory, Convert.ToHexString(inventory.ToBson()),
                    "weapon material never changes consumable inventory");
                harness.Session.character = character = reloaded;
                if (index == 0)
                    Reject("mixed weapon and item material", Request(spares[1].Id, slot: 2, itemId: 3002));
            }
            AssertEqual(0, inventoryCollection.ReplaceOneCalls, "weapon material never saves consumable inventory");
        }



        private static void ValidateNotifyLoginCurrentClientCompatibilityShape()
        {
            NotifyLogin login = new()
            {
                FubenMainLine2Data = new()
                {
                    LastPassStage = new Dictionary<int, long>
                    {
                        [1031] = 10310105,
                        [1131] = 10310212
                    },
                    MainDatas =
                    [
                        new MainLine2MainDatum
                        {
                            Id = 1031,
                            IsAchievementGet = false,
                            MainTreasureIdxs = [0, 1, 2, 3]
                        },
                        new MainLine2MainDatum
                        {
                            Id = 1032,
                            IsAchievementGet = true,
                            MainTreasureIdxs = [0, 1]
                        }
                    ],
                    ChapterDatas =
                    [
                        new MainLine2ChapterDatum
                        {
                            Id = 2008,
                            TreasureIdxs = [0]
                        }
                    ],
                    EggsTreasureDistributeData = [],
                    FirstPassTime = new Dictionary<int, long>
                    {
                        [10310102] = 1744211568,
                        [10310105] = 1744388634
                    },
                    MessageState = [],
                    LastExhibitionChapterId = 25
                },
                TimeLimitCtrlConfigList = [],
                FunctionOpenTimeConfigList = []
            };

            NotifyLogin roundTrip = MessagePackSerializer.Deserialize<NotifyLogin>(MessagePackSerializer.Serialize(login));

            AssertEmptyList(roundTrip.TimeLimitCtrlConfigList, "NotifyLogin TimeLimitCtrlConfigList 4.6 missing-authority boundary");
            AssertEmptyList(roundTrip.FunctionOpenTimeConfigList, "NotifyLogin FunctionOpenTimeConfigList 4.6 missing-authority boundary");

            Type accountModule = RequiredAscNetGameServerType("AscNet.GameServer.Handlers.AccountModule");
            MethodInfo buildNotifyLogin = RequiredMethod(
                accountModule,
                "BuildNotifyLogin",
                BindingFlags.Static | BindingFlags.NonPublic,
                [typeof(Session)]);
            NotifyLogin productionLogin;
            const long notifyLoginPlayerId = 880007;
            using (LoopbackSessionHarness harness = new(
                CreateDrawCompatibilityCharacter(notifyLoginPlayerId),
                CreateDrawCompatibilityPlayer(notifyLoginPlayerId),
                CreateDrawCompatibilityInventory(notifyLoginPlayerId, []),
                "notify-login-time-limit-compat-test"))
            {
                harness.Session.stage = CreateLoginAccountCompatibilityStage(notifyLoginPlayerId);
                harness.Session.stage.Id = ObjectId.GenerateNewId();
                AscNet.Common.Database.Stage.collection.InsertOne(harness.Session.stage);
                productionLogin = buildNotifyLogin.Invoke(null, [harness.Session]) as NotifyLogin
                    ?? throw new InvalidDataException("AccountModule.BuildNotifyLogin returned nil or a non-NotifyLogin payload.");
                AssertEqual(harness.Session.stage.BossSingleActivityNo,
                    AscNet.Common.Database.Stage.Reload(harness.Session.stage.Id, notifyLoginPlayerId).BossSingleActivityNo,
                    "BuildNotifyLogin persists its reconciled Stage ownership epoch");
            }
            if (productionLogin.TimeLimitCtrlConfigList.Count < 2
                || productionLogin.FunctionOpenTimeConfigList.Any(mapping =>
                    !productionLogin.TimeLimitCtrlConfigList.Any(control => control.Id == mapping.TimeId)
                    || mapping.TimeId == 20000))
            {
                throw new InvalidDataException("AccountModule.BuildNotifyLogin must only emit function-time mappings backed by emitted time controls.");
            }


            FubenMainLine2Data fubenMainLine2Data = roundTrip.FubenMainLine2Data
                ?? throw new InvalidDataException("NotifyLogin FubenMainLine2Data serialized as nil.");
            AssertEqual(2, fubenMainLine2Data.LastPassStage.Count, "NotifyLogin FubenMainLine2Data.LastPassStage captured retail shape count");
            AssertEqual(10310105L, fubenMainLine2Data.LastPassStage[1031], "NotifyLogin FubenMainLine2Data.LastPassStage[1031] captured retail shape");
            AssertEqual(10310212L, fubenMainLine2Data.LastPassStage[1131], "NotifyLogin FubenMainLine2Data.LastPassStage[1131] captured retail shape");
            AssertEqual(2, fubenMainLine2Data.MainDatas.Count, "NotifyLogin FubenMainLine2Data.MainDatas captured retail shape count");
            MainLine2MainDatum firstMainLine2Main = fubenMainLine2Data.MainDatas[0];
            AssertEqual(1031, firstMainLine2Main.Id, "NotifyLogin FubenMainLine2Data.MainDatas[0].Id captured retail shape");
            AssertEqual(false, firstMainLine2Main.IsAchievementGet, "NotifyLogin FubenMainLine2Data.MainDatas[0].IsAchievementGet captured retail shape");
            AssertIntegerList([0, 1, 2, 3], firstMainLine2Main.MainTreasureIdxs.Select(idx => (long)idx).ToArray(), "NotifyLogin FubenMainLine2Data.MainDatas[0].MainTreasureIdxs captured retail shape");
            MainLine2MainDatum secondMainLine2Main = fubenMainLine2Data.MainDatas[1];
            AssertEqual(1032, secondMainLine2Main.Id, "NotifyLogin FubenMainLine2Data.MainDatas[1].Id captured retail shape");
            AssertEqual(true, secondMainLine2Main.IsAchievementGet, "NotifyLogin FubenMainLine2Data.MainDatas[1].IsAchievementGet captured retail shape");
            AssertIntegerList([0, 1], secondMainLine2Main.MainTreasureIdxs.Select(idx => (long)idx).ToArray(), "NotifyLogin FubenMainLine2Data.MainDatas[1].MainTreasureIdxs captured retail shape");
            AssertEqual(1, fubenMainLine2Data.ChapterDatas.Count, "NotifyLogin FubenMainLine2Data.ChapterDatas captured retail shape count");
            MainLine2ChapterDatum firstMainLine2Chapter = fubenMainLine2Data.ChapterDatas[0];
            AssertEqual(2008, firstMainLine2Chapter.Id, "NotifyLogin FubenMainLine2Data.ChapterDatas[0].Id captured retail shape");
            AssertIntegerList([0], firstMainLine2Chapter.TreasureIdxs.Select(idx => (long)idx).ToArray(), "NotifyLogin FubenMainLine2Data.ChapterDatas[0].TreasureIdxs captured retail shape");
            AssertEmptyList(fubenMainLine2Data.EggsTreasureDistributeData, "NotifyLogin FubenMainLine2Data.EggsTreasureDistributeData captured retail shape");
            AssertEqual(2, fubenMainLine2Data.FirstPassTime.Count, "NotifyLogin FubenMainLine2Data.FirstPassTime captured retail shape count");
            AssertEqual(1744211568L, fubenMainLine2Data.FirstPassTime[10310102], "NotifyLogin FubenMainLine2Data.FirstPassTime[10310102] captured retail shape");
            AssertEqual(1744388634L, fubenMainLine2Data.FirstPassTime[10310105], "NotifyLogin FubenMainLine2Data.FirstPassTime[10310105] captured retail shape");
            AssertEqual(0, fubenMainLine2Data.MessageState.Count, "NotifyLogin FubenMainLine2Data.MessageState captured retail shape count");
            AssertEqual(25, fubenMainLine2Data.LastExhibitionChapterId, "NotifyLogin FubenMainLine2Data.LastExhibitionChapterId captured retail shape");

        }

        private static void ValidateMongoCommandMetricsCompatibility()
        {
            if (!AscNet.Common.Database.MongoCommandMetrics.Enabled)
                throw new InvalidOperationException("Set ASCNET_MONGO_METRICS=1 to run Mongo command metrics compatibility.");

            const string requestName = "MongoMetricsProbeRequest";
            const int packetId = 91_031;
            IMongoCollection<BsonDocument> collection = AscNet.Common.Common.db.GetCollection<BsonDocument>("mongo_metrics_probe");
            PacketFactory.ReqHandlers.Add(requestName, (session, packet) =>
            {
                FilterDefinition<BsonDocument> filter = Builders<BsonDocument>.Filter.Eq("_id", session.id);
                collection.ReplaceOne(filter, new BsonDocument("_id", session.id), new ReplaceOptions { IsUpsert = true });
                collection.DeleteOne(filter);
                session.SendResponse(new HeartbeatResponse { UtcServerTime = DateTimeOffset.UtcNow.ToUnixTimeSeconds() }, packet.Id);
            });

            try
            {
                using LoopbackSessionHarness harness = new(
                    CreateDrawCompatibilityCharacter(88_011),
                    sessionId: "mongo-metrics-compat-test");
                harness.WriteClientBytes(LoopbackSessionHarness.SerializeClientRequestFrame(requestName, packetId, null));
                AssertHeartbeatResponse(harness, packetId, "Mongo command metrics scoped request");
            }
            finally
            {
                PacketFactory.ReqHandlers.Remove(requestName);
            }
        }

        private static void ValidateSessionClientLoopFramingCompatibility()
        {
            Dictionary<string, RequestPacketHandlerDelegate> handlersSnapshot = new(PacketFactory.ReqHandlers);

            try
            {
                PacketFactory.LoadPacketHandlers();
                AssertSplitClientFrameTailPreservesSecondRequest();
                AssertExactReceiveBufferFillDoesNotDropFollowingRequest();
                AssertOversizedReceiveBufferFrameDoesNotDropFollowingRequest();
                AssertClosedClientSessionIsRemoved();
                AssertConcurrentPushesRemainFramedAndSequenced();
            }
            finally
            {
                PacketFactory.ReqHandlers.Clear();
                foreach (KeyValuePair<string, RequestPacketHandlerDelegate> handler in handlersSnapshot)
                    PacketFactory.ReqHandlers.Add(handler.Key, handler.Value);
            }
        }

        private static void AssertSplitClientFrameTailPreservesSecondRequest()
        {
            const long playerId = 88_007;
            const int firstPacketId = 91_001;
            const int secondPacketId = 91_002;

            using LoopbackSessionHarness harness = new(
                CreateDrawCompatibilityCharacter(playerId),
                CreateDrawCompatibilityPlayer(playerId),
                CreateDrawCompatibilityInventory(playerId, []),
                "session-framing-split-tail-compat-test");

            byte[] firstFrame = LoopbackSessionHarness.SerializeClientRequestFrame(nameof(HeartbeatRequest), firstPacketId, new HeartbeatRequest());
            byte[] secondFrame = LoopbackSessionHarness.SerializeClientRequestFrame(nameof(HeartbeatRequest), secondPacketId, new HeartbeatRequest());
            int secondFramePrefixLength = sizeof(int) + 1;
            if (secondFrame.Length <= secondFramePrefixLength)
                throw new InvalidDataException("Session.ClientLoop split-frame test setup error: HeartbeatRequest frame is too small to split after the payload begins.");

            byte[] firstWrite = GC.AllocateUninitializedArray<byte>(firstFrame.Length + secondFramePrefixLength);
            firstFrame.AsSpan().CopyTo(firstWrite);
            secondFrame.AsSpan(0, secondFramePrefixLength).CopyTo(firstWrite.AsSpan(firstFrame.Length));

            harness.WriteClientBytes(firstWrite);
            AssertHeartbeatResponse(harness, firstPacketId, "Session.ClientLoop split tail first HeartbeatRequest response before second tail");

            harness.WriteClientBytes(secondFrame.AsSpan(secondFramePrefixLength));
            AssertHeartbeatResponse(harness, secondPacketId, "Session.ClientLoop split tail second HeartbeatRequest response after tail");
        }

        private static void AssertExactReceiveBufferFillDoesNotDropFollowingRequest()
        {
            const long playerId = 88_008;
            const int receiveBufferLength = 1 << 16;
            const int fillingPacketId = 91_011;
            const int followingPacketId = 91_012;

            using LoopbackSessionHarness harness = new(
                CreateDrawCompatibilityCharacter(playerId),
                CreateDrawCompatibilityPlayer(playerId),
                CreateDrawCompatibilityInventory(playerId, []),
                "session-framing-exact-buffer-compat-test");

            byte[] fillingFrame = LoopbackSessionHarness.SerializeClientRequestFrameWithTotalLength(
                nameof(HeartbeatRequest),
                fillingPacketId,
                receiveBufferLength);
            byte[] followingFrame = LoopbackSessionHarness.SerializeClientRequestFrame(nameof(HeartbeatRequest), followingPacketId, new HeartbeatRequest());
            byte[] combinedWrite = GC.AllocateUninitializedArray<byte>(fillingFrame.Length + followingFrame.Length);
            fillingFrame.AsSpan().CopyTo(combinedWrite);
            followingFrame.AsSpan().CopyTo(combinedWrite.AsSpan(fillingFrame.Length));

            harness.WriteClientBytes(combinedWrite);
            AssertHeartbeatResponse(harness, fillingPacketId, "Session.ClientLoop exact receive-buffer fill HeartbeatRequest response");
            AssertHeartbeatResponse(harness, followingPacketId, "Session.ClientLoop request following exact receive-buffer fill response");
        }

        private static void AssertOversizedReceiveBufferFrameDoesNotDropFollowingRequest()
        {
            const long playerId = 88_009;
            const int historicalReceiveBufferLength = 1 << 16;
            const int oversizedFrameLength = historicalReceiveBufferLength + 1;
            const int oversizedPacketId = 91_021;
            const int followingPacketId = 91_022;

            using LoopbackSessionHarness harness = new(
                CreateDrawCompatibilityCharacter(playerId),
                CreateDrawCompatibilityPlayer(playerId),
                CreateDrawCompatibilityInventory(playerId, []),
                "session-framing-oversized-buffer-compat-test");

            byte[] oversizedFrame = LoopbackSessionHarness.SerializeClientRequestFrameWithTotalLength(
                nameof(HeartbeatRequest),
                oversizedPacketId,
                oversizedFrameLength);
            byte[] followingFrame = LoopbackSessionHarness.SerializeClientRequestFrame(nameof(HeartbeatRequest), followingPacketId, new HeartbeatRequest());
            byte[] combinedWrite = GC.AllocateUninitializedArray<byte>(oversizedFrame.Length + followingFrame.Length);
            oversizedFrame.AsSpan().CopyTo(combinedWrite);
            followingFrame.AsSpan().CopyTo(combinedWrite.AsSpan(oversizedFrame.Length));

            harness.WriteClientBytes(combinedWrite);
            AssertHeartbeatResponse(harness, oversizedPacketId, "Session.ClientLoop oversized receive-buffer HeartbeatRequest response");
            AssertHeartbeatResponse(harness, followingPacketId, "Session.ClientLoop request following oversized receive-buffer response");
        }

        private static void AssertClosedClientSessionIsRemoved()
        {
            const string sessionId = "session-client-loop-cleanup-compat-test";
            TcpListener listener = new(IPAddress.Loopback, port: 0);
            listener.Start();
            using TcpClient clientSide = new(AddressFamily.InterNetwork);
            clientSide.Connect((IPEndPoint)listener.LocalEndpoint);
            using TcpClient sessionSide = listener.AcceptTcpClient();
            Session session = new(sessionId, sessionSide);

            try
            {
                if (!Server.Instance.Sessions.TryAdd(sessionId, session))
                    throw new InvalidDataException("Session.ClientLoop cleanup test could not register its session.");

                session.Start();
                clientSide.Close();
                if (!session.Completion.Wait(TimeSpan.FromSeconds(5)))
                    throw new InvalidDataException("Session.ClientLoop cleanup test timed out waiting for client closure.");
                if (Server.Instance.Sessions.ContainsKey(sessionId))
                    throw new InvalidDataException("Session.ClientLoop cleanup test left a closed session registered.");
            }
            finally
            {
                Server.Instance.Sessions.TryRemove(sessionId, out _);
                listener.Stop();
            }
        }

        private static void AssertIdleClientSessionTimesOut()
        {
            const string sessionId = "session-client-loop-idle-timeout-compat-test";
            TcpListener listener = new(IPAddress.Loopback, port: 0);
            listener.Start();
            using TcpClient clientSide = new(AddressFamily.InterNetwork);
            clientSide.Connect((IPEndPoint)listener.LocalEndpoint);
            using TcpClient sessionSide = listener.AcceptTcpClient();
            Session session = new(sessionId, sessionSide);
            DateTime started = DateTime.UtcNow;

            try
            {
                if (!Server.Instance.Sessions.TryAdd(sessionId, session))
                    throw new InvalidDataException("Session.ClientLoop timeout test could not register its session.");

                session.Start();
                if (!session.Completion.Wait(TimeSpan.FromSeconds(12)))
                    throw new InvalidDataException("Session.ClientLoop did not enforce its idle timeout.");
                if (DateTime.UtcNow - started < TimeSpan.FromSeconds(9))
                    throw new InvalidDataException("Session.ClientLoop disconnected before its idle timeout.");
                if (Server.Instance.Sessions.ContainsKey(sessionId))
                    throw new InvalidDataException("Session.ClientLoop timeout test left an idle session registered.");
            }
            finally
            {
                Server.Instance.Sessions.TryRemove(sessionId, out _);
                listener.Stop();
            }
        }

        private static void AssertConcurrentPushesRemainFramedAndSequenced()
        {
            const int senderCount = 16;
            const int pushesPerSender = 16;
            const int pushCount = senderCount * pushesPerSender;
            using LoopbackSessionHarness harness = new(
                CreateDrawCompatibilityCharacter(88_010),
                sessionId: "session-concurrent-push-compat-test");
            using ManualResetEventSlim start = new();

            Task<Packet[]> reader = Task.Run(() =>
            {
                Packet[] packets = new Packet[pushCount];
                for (int index = 0; index < packets.Length; index++)
                    packets[index] = harness.ReadPacket($"Session concurrent push {index + 1}");
                return packets;
            });
            Task[] senders = Enumerable.Range(0, senderCount)
                .Select(sender => Task.Run(() =>
                {
                    start.Wait();
                    for (int index = 0; index < pushesPerSender; index++)
                        harness.Session.SendPush("ConcurrentPush", MessagePackSerializer.Serialize((sender, index)));
                }))
                .ToArray();

            start.Set();
            Task.WaitAll(senders);
            Packet[] packets = reader.GetAwaiter().GetResult();
            for (int index = 0; index < packets.Length; index++)
            {
                Packet packet = packets[index];
                AssertEqual(Packet.ContentType.Push, packet.Type, $"Session concurrent push {index + 1} packet type");
                AssertEqual(index + 1, packet.No, $"Session concurrent push {index + 1} sequence");
                Packet.Push push = MessagePackSerializer.Deserialize<Packet.Push>(packet.Content);
                AssertEqual("ConcurrentPush", push.Name, $"Session concurrent push {index + 1} name");
            }
        }

        private static void AssertHeartbeatResponse(LoopbackSessionHarness harness, int expectedPacketId, string name)
        {
            HeartbeatResponse response = ReadResponsePayload<HeartbeatResponse>(
                harness,
                expectedPacketId,
                nameof(HeartbeatResponse),
                name);
            if (response.UtcServerTime <= 0)
                throw new InvalidDataException($"{name}: expected a positive server UTC timestamp.");
        }

        private static Packet.Push ReadStartupPush(LoopbackSessionHarness harness, string name)
        {
            Packet packet = harness.ReadPacket(name);
            AssertEqual(Packet.ContentType.Push, packet.Type, $"{name} packet type");
            return MessagePackSerializer.Deserialize<Packet.Push>(packet.Content);
        }

        private static TPayload DeserializeStartupPush<TPayload>(
            IReadOnlyDictionary<string, Packet.Push> startupPushesByName,
            string pushName,
            string name)
        {
            if (!startupPushesByName.TryGetValue(pushName, out Packet.Push? push))
                throw new InvalidDataException($"{name}: expected {pushName} during login startup.");

            return MessagePackSerializer.Deserialize<TPayload>(push.Content);
        }

        private static void ValidateLoginAccountCompatibility()
        {
            ValidateLoginAccountNotifyLoginShape();
            ValidateSignInDailyRewardCompatibility();
            ValidateNewPlayerRewardCompatibility();
            ValidateNewbieRewardCompatibility();
            ValidateActivenessRewardCompatibility();
            ValidateAchievementRewardCompatibility();
            ValidateLoginStartupPushOrder();
            ValidateReconnectAckClientPushNoReplayStabilityCompatibility();
            ValidateClientVersionRequestCompatibility();
            ValidateLoginAccountNoticeFixtures();
            ValidateSyncReadGameNoticeRequestCompatibility();
            ValidateLoginHomeStateResponseCompatibility();
            ValidateEquipReferenceNormalizationCompatibility();
        }

        private static void ValidateEquipReferenceNormalizationCompatibility()
        {
            TeamPrefabEquipEntry retained = new()
            {
                EquipId = 7,
                ResonanceDict = new() { [1] = 2 },
                WeaponOverrunSuitId = 3
            };
            byte[] retainedBefore = retained.ToBson();
            AscNet.Common.Database.Player player = CreateDrawCompatibilityPlayer(88_004);
            player.TeamPrefabs =
            [
                new TeamPrefabData
                {
                    TeamId = 1,
                    TeamName = "retain metadata",
                    EquipData = new()
                    {
                        [1] = new TeamPrefabEquipData
                        {
                            EquipDataDict = new()
                            {
                                [1] = retained,
                                [2] = new TeamPrefabEquipEntry { EquipId = 8 }
                            }
                        }
                    }
                }
            ];
            player.EquipChipGroups =
            [
                new EquipChipGroupData
                {
                    GroupId = 1,
                    Name = "retain metadata",
                    CharacterId = 2,
                    ChipIdList = [7, 8]
                }
            ];

            AssertEqual(true, player.NormalizeEquipReferences(new HashSet<uint> { 7 }),
                "equip reference normalization removes stale references");
            AssertEqual(true, player.IsEquipInTeamPrefab(7), "equip reference normalization retains valid prefab equip");
            AssertEqual(false, player.IsEquipInTeamPrefab(8), "equip reference normalization removes stale prefab equip");
            AssertEqual(true, player.IsEquipInChipGroup(7), "equip chip-group predicate finds actual membership");
            AssertEqual(false, player.IsEquipInChipGroup(8), "equip chip-group predicate excludes stale membership");
            AssertEqual(false, player.IsEquipInChipGroup(0), "equip chip-group predicate excludes zero");
            AssertEqual("retain metadata", player.TeamPrefabs.Single().TeamName,
                "equip reference normalization preserves prefab metadata");
            AssertEqual("retain metadata", player.EquipChipGroups.Single().Name,
                "equip reference normalization preserves chip-group metadata");
            AssertEqual(Convert.ToHexString(retainedBefore),
                Convert.ToHexString(player.TeamPrefabs.Single().EquipData[1]!.EquipDataDict[1].ToBson()),
                "equip reference normalization preserves valid prefab entry bytes");
            AssertIntegerList([7], player.EquipChipGroups.Single().ChipIdList.Select(id => (long)id).ToArray(),
                "equip reference normalization retains valid chip ids");
            AssertEqual(false, player.NormalizeEquipReferences(new HashSet<uint> { 7 }),
                "equip reference normalization is idempotent");

            player.TeamPrefabs = null!;
            player.EquipChipGroups = null!;
            AssertEqual(true, player.NormalizeEquipReferences(new HashSet<uint>()),
                "equip reference normalization initializes null collections");
            AssertEqual(0, player.TeamPrefabs.Count, "equip reference normalization initializes prefab list");
            AssertEqual(0, player.EquipChipGroups.Count, "equip reference normalization initializes chip-group list");
        }


        private static void ValidateLoginAccountNotifyLoginShape()
        {
            Type accountModule = RequiredAscNetGameServerType("AscNet.GameServer.Handlers.AccountModule");
            MethodInfo buildNotifyLogin = RequiredMethod(
                accountModule,
                "BuildNotifyLogin",
                BindingFlags.Static | BindingFlags.NonPublic,
                [typeof(Session)]);

            const long playerId = 88_001;
            const long existingAccountStageId = 10010801;
            const long passedStarsMark = 7;
            AscNet.Common.Database.Player player = CreateDrawCompatibilityPlayer(playerId);
            player.UseBackgroundId = 14_099_999;
            player.LastSignInTime = 0;
            player.PlayerData.Level = 7;
            long[] partialExistingCommunicationIds = [100, 102, 103, 104, 3, 2, 26];
            long[] expectedRetailCommunicationIds =
            [
                101, 102, 103, 104, 1, 105, 2, 3, 111, 106, 4, 5, 107, 108, 6, 7, 8, 9, 109,
                10, 11, 112, 12, 110, 14, 19, 25, 18, 20, 22, 24, 555, 21, 23, 599, 600,
                3108, 4108, 557, 558, 601, 602, 603, 604, 605, 556, 606, 607, 608, 609
            ];
            player.PlayerData.Communications = partialExistingCommunicationIds.ToList();
            AscNet.Common.Database.Character character = CreateDrawCompatibilityCharacter(playerId);
            CharacterData[] ownedCharacters =
            [
                CreateLoginAccountCompatibilityCharacter(1021001, fashionId: 3021001),
                CreateLoginAccountCompatibilityCharacter(1031001, fashionId: 3031001)
            ];
            character.Characters.AddRange(ownedCharacters);
            AscNet.Common.Database.Stage stage = CreateLoginAccountCompatibilityStage(playerId);
            stage.Id = ObjectId.GenerateNewId();
            stage.AddStage(new StageDatum
            {
                StageId = existingAccountStageId,
                StarsMark = passedStarsMark,
                Passed = true,
                PassTimesToday = 0,
                PassTimesTotal = 1,
                BuyCount = 0,
                Score = 0,
                LastPassTime = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                RefreshTime = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                CreateTime = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                BestRecordTime = 0,
                LastRecordTime = 0,
                BestCardIds = [1021001],
                LastCardIds = [1021001]
            });
            AscNet.Common.Database.Stage.collection.InsertOne(stage);
            HashSet<long> initialStageIds = stage.Stages.Keys.ToHashSet();

            NotifyLogin productionLogin;
            using (LoopbackSessionHarness harness = new(
                character,
                player,
                CreateDrawCompatibilityInventory(playerId, []),
                "login-account-notify-login-compat-test"))
            {
                harness.Session.stage = stage;
                productionLogin = buildNotifyLogin.Invoke(null, [harness.Session]) as NotifyLogin
                    ?? throw new InvalidDataException("AccountModule.BuildNotifyLogin returned nil or a non-NotifyLogin payload.");
            }

            NotifyLogin roundTrip = MessagePackSerializer.Deserialize<NotifyLogin>(
                MessagePackSerializer.Serialize(productionLogin));

            if (roundTrip.SignInfos is null || roundTrip.SignInfos.Count == 0)
                throw new InvalidDataException("NotifyLogin SignInfos MessagePack round-trip: expected current sign-in schedule entries.");
            List<SignInfo> currentSignInfos = roundTrip.SignInfos.Where(signInfo => signInfo.Id == 1).ToList();
            AssertEqual(1, currentSignInfos.Count, "NotifyLogin SignInfos unsigned current daily reward entry count");
            AssertEqual(false, currentSignInfos[0].Got, "NotifyLogin SignInfos unsigned current daily reward Got");
            AssertEqual(1L, currentSignInfos[0].Day, "NotifyLogin SignInfos unsigned current daily reward Day");

            if (roundTrip.HaveBackgroundIds is null || roundTrip.HaveBackgroundIds.Count == 0)
                throw new InvalidDataException("NotifyLogin HaveBackgroundIds MessagePack round-trip: expected initialized owned background ids.");
            if (!roundTrip.HaveBackgroundIds.Contains(player.UseBackgroundId))
                throw new InvalidDataException($"NotifyLogin HaveBackgroundIds MessagePack round-trip: missing selected background id {player.UseBackgroundId}.");

            if (roundTrip.TimeLimitCtrlConfigList is null
                || roundTrip.TimeLimitCtrlConfigList.Select(control => control.Id).Distinct().Count() < 2
                || roundTrip.FunctionOpenTimeConfigList.Any(mapping =>
                    !roundTrip.TimeLimitCtrlConfigList.Any(control => control.Id == mapping.TimeId)
                    || mapping.TimeId == 20000))
            {
                throw new InvalidDataException("NotifyLogin must only emit function-time mappings backed by emitted time controls.");
            }

            if (roundTrip.DlcPlayerData is null)
                throw new InvalidDataException("NotifyLogin DlcPlayerData MessagePack round-trip: expected initialized DLC player data.");
            if (roundTrip.DlcCharacterList is null)
                throw new InvalidDataException("NotifyLogin DlcCharacterList MessagePack round-trip: expected initialized DLC character list.");
            HashSet<uint> dlcCharacterIds = roundTrip.DlcCharacterList.Select(dlcCharacter => dlcCharacter.Id).ToHashSet();
            foreach (CharacterData ownedCharacter in ownedCharacters)
            {
                if (!dlcCharacterIds.Contains(ownedCharacter.Id))
                    throw new InvalidDataException($"NotifyLogin DlcCharacterList MessagePack round-trip: missing owned character {ownedCharacter.Id}.");
            }

            if (roundTrip.RedPointRecords is null)
                throw new InvalidDataException("NotifyLogin RedPointRecords MessagePack round-trip: expected initialized red-point records.");
            AssertEqual(0, roundTrip.PlayerData.GuideData?.Count ?? 0,
                "NotifyLogin PlayerData.GuideData remains empty until validated GuideComplete requests");
            if (roundTrip.FubenData?.StageData is not { } loginStageData)
                throw new InvalidDataException("NotifyLogin FubenData.StageData MessagePack round-trip: expected initialized account stages.");
            if (!loginStageData.TryGetValue(existingAccountStageId, out StageDatum? loginStage) || !loginStage.Passed)
                throw new InvalidDataException("NotifyLogin FubenData.StageData MessagePack round-trip: expected completed account stages for unlocked home features.");
            AssertEqual(0,
                loginStageData.Count(stage =>
                    !initialStageIds.Contains(stage.Key)
                    && stage.Value.Passed),
                "NotifyLogin does not synthesize completed stage progress");
            AssertEqual(0,
                stage.Stages.Count(stage =>
                    !initialStageIds.Contains(stage.Key)
                    && stage.Value.Passed),
                "NotifyLogin does not persist synthesized completed stage progress");
            AssertEqual(player.PlayerData.Level, roundTrip.PlayerData.Level, "NotifyLogin PlayerData.Level MessagePack round-trip");
            AssertEqual(true, roundTrip.IsSetFightCgEnable, "NotifyLogin IsSetFightCgEnable MessagePack round-trip");
            AssertCommunicationIdSet(
                expectedRetailCommunicationIds.Concat([100L, 26L]).ToArray(),
                roundTrip.PlayerData.Communications,
                "NotifyLogin PlayerData.Communications MessagePack round-trip partial existing profile retail defaults plus extras");
            AssertEqual(0, roundTrip.PlayerData.Marks.Count,
                "NotifyLogin PlayerData.Marks remains empty until validated ChangePlayerMark requests");
            if (roundTrip.FashionSuitList is null)
                throw new InvalidDataException("NotifyLogin FashionSuitList MessagePack round-trip: expected initialized list.");
            if (roundTrip.FashionColors is null)
                throw new InvalidDataException("NotifyLogin FashionColors MessagePack round-trip: expected initialized list.");


            static void AssertCommunicationIdSet(IReadOnlyList<long> expectedIds, IReadOnlyList<long> actualIds, string name)
            {
                HashSet<long> expectedDistinctIds = expectedIds.ToHashSet();
                HashSet<long> actualDistinctIds = actualIds.ToHashSet();

                AssertEqual(expectedDistinctIds.Count, actualDistinctIds.Count, $"{name} distinct count");
                AssertEqual(actualIds.Count, actualDistinctIds.Count, $"{name} duplicate count");
                foreach (long expectedId in expectedDistinctIds.Order())
                {
                    if (!actualDistinctIds.Contains(expectedId))
                        throw new InvalidDataException($"{name}: missing communication id {expectedId}.");
                }

                foreach (long actualId in actualDistinctIds.Order())
                {
                    if (!expectedDistinctIds.Contains(actualId))
                        throw new InvalidDataException($"{name}: unexpected communication id {actualId}.");
                }
            }
        }

        private static void ValidateSignInDailyRewardCompatibility()
        {
            using MongoCollectionOverride mongoOverride = MongoCollectionOverride.InstallForDailySignInCompatibility(
                out RecordingMongoCollectionProxy<AscNet.Common.Database.Player> playerCollection,
                out RecordingMongoCollectionProxy<AscNet.Common.Database.Character> characterCollection,
                out RecordingMongoCollectionProxy<AscNet.Common.Database.Inventory> inventoryCollection);
            Type signInModule = RequiredAscNetGameServerType("AscNet.GameServer.Handlers.SignInModule");
            MethodInfo buildLoginSignInfos = RequiredMethod(
                signInModule,
                "BuildLoginSignInfos",
                BindingFlags.Static | BindingFlags.NonPublic,
                [typeof(AscNet.Common.Database.Player)]);
            const long playerId = 88_002;
            AscNet.Common.Database.Player player = CreateDrawCompatibilityPlayer(playerId);
            player.LastSignInTime = 0;
            AscNet.Common.Database.Inventory inventory = CreateDrawCompatibilityInventory(playerId, []);

            SignInfo BuildCurrentSignInInfo(AscNet.Common.Database.Player currentPlayer)
            {
                List<SignInfo> signInfos = (List<SignInfo>)(buildLoginSignInfos.Invoke(null, [currentPlayer])
                    ?? throw new InvalidDataException("BuildLoginSignInfos returned no sign-in data."));
                return signInfos.Single(signInfo => signInfo.Id == 1);
            }

            SignInfo initialSignIn = BuildCurrentSignInInfo(player);
            AssertEqual(1L, initialSignIn.Round, "NotifyLogin first daily reward Round");
            AssertEqual(1L, initialSignIn.Day, "NotifyLogin first daily reward Day");
            AssertEqual(false, initialSignIn.Got, "NotifyLogin first daily reward Got");
            AssertEqual(0L, initialSignIn.FinishDay, "NotifyLogin first daily reward neutral FinishDay");
            SignInTable dailySignIn = TableReaderV2.Parse<SignInTable>().Single(row => row.Type == 1);
            long dailySignInId = Convert.ToInt64(dailySignIn.Id);
            long dailySignInTimeId = Convert.ToInt64(dailySignIn.TimeId);
            Type accountModule = RequiredAscNetGameServerType("AscNet.GameServer.Handlers.AccountModule");
            MethodInfo buildTimeLimitControls = RequiredMethod(
                accountModule,
                "BuildTimeLimitControlConfigList",
                BindingFlags.Static | BindingFlags.NonPublic,
                [typeof(DateTimeOffset), typeof(bool)]);
            foreach (DateTimeOffset now in new[] { DateTimeOffset.UnixEpoch, DateTimeOffset.UtcNow })
            {
                List<TimeLimitCtrlConfigList> timeLimitControls =
                    (List<TimeLimitCtrlConfigList>)(buildTimeLimitControls.Invoke(null, [now, false])
                        ?? throw new InvalidDataException("BuildTimeLimitControlConfigList returned no controls."));
                TimeLimitCtrlConfigList dailySignInControl =
                    timeLimitControls.Single(control => control.Id == dailySignInTimeId);
                AssertEqual(0L, dailySignInControl.StartTime, "daily SignIn TimeLimitCtrlConfigList StartTime");
                AssertEqual(0L, dailySignInControl.EndTime, "daily SignIn TimeLimitCtrlConfigList EndTime");
            }

            using LoopbackSessionHarness harness = new(
                CreateDrawCompatibilityCharacter(playerId),
                player,
                inventory,
                "login-account-sign-in-compat-test");

            const int firstPacketId = 13_001;
            InvokeRegisteredRequestHandler(
                nameof(SignInRequest),
                harness.Session,
                firstPacketId,
                new SignInRequest { Id = 1 });
            SignInResponse firstResponse = (SignInResponse)ReadResponsePayload(
                harness,
                firstPacketId,
                nameof(SignInResponse),
                "SignInRequest first daily reward response",
                typeof(SignInResponse),
                maxPacketsToRead: 2);

            AssertEqual(0, firstResponse.Code, "SignInResponse first daily reward Code");
            AssertEqual(1, firstResponse.RewardGoodsList.Count, "SignInResponse first daily reward count");
            RewardGoods firstReward = firstResponse.RewardGoodsList[0];
            AssertEqual((int)RewardType.Item, firstReward.RewardType, "SignInResponse first daily reward RewardType");
            AssertEqual(AscNet.Common.Database.Inventory.Coin, firstReward.TemplateId, "SignInResponse first daily reward TemplateId");
            AssertEqual(10_000, firstReward.Count, "SignInResponse first daily reward Count");
            AssertEqual(50_000, firstReward.Id, "SignInResponse first daily reward Id");
            AssertEqual(false, firstReward.IsGift, "SignInResponse first daily reward IsGift");
            AssertEqual(0, firstReward.RewardMulti, "SignInResponse first daily reward RewardMulti");
            AscNet.Common.Database.PlayerSignInState dailyState =
                player.SignInStates.Single(state => state.Id == 1);
            if (dailyState.LastSignInTime <= 0)
                throw new InvalidDataException("SignInRequest first daily reward: expected per-sign LastSignInTime to be recorded.");
            AssertEqual(1L, dailyState.ClaimCount, "SignInRequest first daily reward claim count");

            Item coinAfterFirstSignIn = inventory.Items.Single(item => item.Id == AscNet.Common.Database.Inventory.Coin);
            AssertEqual(10_000L, coinAfterFirstSignIn.Count, "SignInRequest first daily reward inventory coin count");
            AssertEqual(1, playerCollection.ReplaceOneCalls, "SignInRequest first daily reward persisted player saves");
            AssertEqual(1, characterCollection.ReplaceOneCalls, "SignInRequest first daily reward persisted character saves");
            AssertEqual(1, inventoryCollection.ReplaceOneCalls, "SignInRequest first daily reward persisted inventory saves");

            const int secondPacketId = 13_002;
            InvokeRegisteredRequestHandler(
                nameof(SignInRequest),
                harness.Session,
                secondPacketId,
                new SignInRequest { Id = 1 });
            SignInResponse secondResponse = (SignInResponse)ReadResponsePayload(
                harness,
                secondPacketId,
                nameof(SignInResponse),
                "SignInRequest duplicate same-day response",
                typeof(SignInResponse),
                maxPacketsToRead: 1);

            AssertEqual(0, secondResponse.Code, "SignInResponse duplicate same-day Code");
            AssertEmptyList(secondResponse.RewardGoodsList, "SignInResponse duplicate same-day RewardGoodsList");
            Item coinAfterSecondSignIn = inventory.Items.Single(item => item.Id == AscNet.Common.Database.Inventory.Coin);
            AssertEqual(10_000L, coinAfterSecondSignIn.Count, "SignInRequest duplicate same-day inventory coin count");
            AssertEqual(1L, dailyState.ClaimCount, "SignInRequest duplicate same-day claim count");
            AssertEqual(1, playerCollection.ReplaceOneCalls, "SignInRequest duplicate same-day player saves");

            AscNet.Common.Database.Player persistedPlayer = playerCollection.LastReplacement
                ?? throw new InvalidDataException("SignInRequest first daily reward: expected a persisted player replacement.");
            byte[] serializedPlayer = persistedPlayer.ToBson();
            BsonDocument playerDocument = MongoDB.Bson.Serialization.BsonSerializer.Deserialize<BsonDocument>(serializedPlayer);
            AssertEqual(true, playerDocument.Contains("sign_in_states"), "Player BSON persists per-sign state");
            AscNet.Common.Database.Player reloadedPlayer =
                MongoDB.Bson.Serialization.BsonSerializer.Deserialize<AscNet.Common.Database.Player>(serializedPlayer);
            AssertEqual(1L, reloadedPlayer.SignInStates.Single(state => state.Id == 1).ClaimCount,
                "Player BSON reloaded daily reward claim count");

            SignInfo signedTodaySignIn = BuildCurrentSignInInfo(reloadedPlayer);
            AssertEqual(1L, signedTodaySignIn.Round, "NotifyLogin claimed daily reward Round");
            AssertEqual(1L, signedTodaySignIn.Day, "NotifyLogin claimed daily reward Day");
            AssertEqual(true, signedTodaySignIn.Got, "NotifyLogin claimed daily reward Got");
            AssertEqual(0L, signedTodaySignIn.FinishDay, "NotifyLogin claimed daily reward stable FinishDay");
            reloadedPlayer.SignInStates.Single(state => state.Id == 1).LastSignInTime =
                DateTimeOffset.UtcNow.AddDays(-1).ToUnixTimeSeconds();
            SignInfo nextDaySignIn = BuildCurrentSignInInfo(reloadedPlayer);
            AssertEqual(1L, nextDaySignIn.Round, "NotifyLogin next daily reward Round");
            AssertEqual(2L, nextDaySignIn.Day, "NotifyLogin next daily reward Day");
            AssertEqual(false, nextDaySignIn.Got, "NotifyLogin next daily reward Got");
            AssertEqual(0L, nextDaySignIn.FinishDay, "NotifyLogin next daily reward stable FinishDay");

            using LoopbackSessionHarness nextDayHarness = new(
                CreateDrawCompatibilityCharacter(playerId),
                reloadedPlayer,
                CreateDrawCompatibilityInventory(playerId, []),
                "login-account-sign-in-reload-compat-test");

            const int nextDayPacketId = 13_003;
            InvokeRegisteredRequestHandler(
                nameof(SignInRequest),
                nextDayHarness.Session,
                nextDayPacketId,
                new SignInRequest { Id = 1 });
            SignInResponse nextDayResponse = (SignInResponse)ReadResponsePayload(
                nextDayHarness,
                nextDayPacketId,
                nameof(SignInResponse),
                "SignInRequest next daily reward response",
                typeof(SignInResponse),
                maxPacketsToRead: 2);

            AssertEqual(0, nextDayResponse.Code, "SignInResponse next daily reward Code");
            AssertEqual(1, nextDayResponse.RewardGoodsList.Count, "SignInResponse next daily reward count");
            RewardGoods nextDayReward = nextDayResponse.RewardGoodsList[0];
            AssertEqual((int)RewardType.Equip, nextDayReward.RewardType, "SignInResponse next daily reward RewardType");
            AssertEqual(3_914_001, nextDayReward.TemplateId, "SignInResponse next daily reward TemplateId");
            AssertEqual(1, nextDayReward.Count, "SignInResponse next daily reward Count");
            AssertEqual(50_010, nextDayReward.Id, "SignInResponse next daily reward Id");
            AssertEqual(2L, reloadedPlayer.SignInStates.Single(state => state.Id == 1).ClaimCount,
                "SignInRequest next daily reward claim count");
            AssertEqual(2, playerCollection.ReplaceOneCalls, "SignInRequest next daily reward persisted player saves");
            AssertEqual(2, characterCollection.ReplaceOneCalls, "SignInRequest next daily reward persisted character saves");
            AssertEqual(2, inventoryCollection.ReplaceOneCalls, "SignInRequest next daily reward persisted inventory saves");
            if (characterCollection.LastReplacement?.Equips.Count != 1)
                throw new InvalidDataException("SignInRequest next daily reward: expected the claimed equipment to be persisted.");
        }
        private static void ValidateNewPlayerRewardCompatibility()
        {
            using MongoCollectionOverride mongoOverride = MongoCollectionOverride.InstallForDailySignInCompatibility(
                out RecordingMongoCollectionProxy<AscNet.Common.Database.Player> playerCollection,
                out RecordingMongoCollectionProxy<AscNet.Common.Database.Character> characterCollection,
                out RecordingMongoCollectionProxy<AscNet.Common.Database.Inventory> inventoryCollection);
            const long playerId = 88_042;
            const int activeness = 60;
            AscNet.Common.Database.Player player = CreateDrawCompatibilityPlayer(playerId);
            player.MissionProgress = new AscNet.Common.Database.MissionProgressState();
            AscNet.Common.Database.Inventory inventory = CreateDrawCompatibilityInventory(
                playerId,
                [new Item { Id = 20, Count = activeness }]);
            using LoopbackSessionHarness harness = new(
                CreateDrawCompatibilityCharacter(playerId),
                player,
                inventory,
                "new-player-reward-compat-test");

            RequestPacketHandlerDelegate handler = GetRegisteredRequestHandler("GetNewPlayerRewardRequest");
            const int firstPacketId = 13_101;
            handler.Invoke(harness.Session, new Packet.Request
            {
                Id = firstPacketId,
                Name = "GetNewPlayerRewardRequest",
                Content = [0xC0]
            });
            GetNewPlayerRewardResponse firstResponse = (GetNewPlayerRewardResponse)ReadResponsePayload(
                harness,
                firstPacketId,
                nameof(GetNewPlayerRewardResponse),
                "GetNewPlayerRewardRequest eligible response",
                typeof(GetNewPlayerRewardResponse),
                maxPacketsToRead: 8);
            AssertEqual(0, firstResponse.Code, "GetNewPlayerRewardResponse eligible Code");
            AssertEqual(1, firstResponse.RewardGoodsList.Count, "GetNewPlayerRewardResponse highest milestone reward count");
            AssertIntegerList([60], player.MissionProgress.NewPlayerRewardRecords.Select(value => (long)value).ToArray(), "GetNewPlayerRewardRequest first persisted milestone");
            AssertEqual(1, playerCollection.ReplaceOneCalls, "GetNewPlayerRewardRequest player save count");
            AssertEqual(1, characterCollection.ReplaceOneCalls, "GetNewPlayerRewardRequest character save count");
            AssertEqual(1, inventoryCollection.ReplaceOneCalls, "GetNewPlayerRewardRequest inventory save count");

            const int secondPacketId = 13_102;
            handler.Invoke(harness.Session, new Packet.Request
            {
                Id = secondPacketId,
                Name = "GetNewPlayerRewardRequest",
                Content = [0xC0]
            });
            GetNewPlayerRewardResponse secondResponse = (GetNewPlayerRewardResponse)ReadResponsePayload(
                harness,
                secondPacketId,
                nameof(GetNewPlayerRewardResponse),
                "GetNewPlayerRewardRequest second eligible response",
                typeof(GetNewPlayerRewardResponse),
                maxPacketsToRead: 4);
            AssertEqual(0, secondResponse.Code, "GetNewPlayerRewardResponse second eligible Code");
            AssertEqual(1, secondResponse.RewardGoodsList.Count, "GetNewPlayerRewardResponse second milestone reward count");
            AssertIntegerList([40, 60], player.MissionProgress.NewPlayerRewardRecords.Select(value => (long)value).ToArray(), "GetNewPlayerRewardRequest second persisted milestone");

            const int thirdPacketId = 13_103;
            handler.Invoke(harness.Session, new Packet.Request
            {
                Id = thirdPacketId,
                Name = "GetNewPlayerRewardRequest",
                Content = [0xC0]
            });
            GetNewPlayerRewardResponse thirdResponse = (GetNewPlayerRewardResponse)ReadResponsePayload(
                harness,
                thirdPacketId,
                nameof(GetNewPlayerRewardResponse),
                "GetNewPlayerRewardRequest third eligible response",
                typeof(GetNewPlayerRewardResponse),
                maxPacketsToRead: 4);
            AssertEqual(0, thirdResponse.Code, "GetNewPlayerRewardResponse third eligible Code");
            AssertEqual(1, thirdResponse.RewardGoodsList.Count, "GetNewPlayerRewardResponse third milestone reward count");
            AssertIntegerList([20, 40, 60], player.MissionProgress.NewPlayerRewardRecords.Select(value => (long)value).ToArray(), "GetNewPlayerRewardRequest third persisted milestone");

            const int duplicatePacketId = 13_104;
            handler.Invoke(harness.Session, new Packet.Request
            {
                Id = duplicatePacketId,
                Name = "GetNewPlayerRewardRequest",
                Content = [0xC0]
            });
            GetNewPlayerRewardResponse duplicateResponse = ReadResponsePayload<GetNewPlayerRewardResponse>(
                harness,
                duplicatePacketId,
                nameof(GetNewPlayerRewardResponse),
                "GetNewPlayerRewardRequest duplicate response");
            AssertEqual(20026006, duplicateResponse.Code, "GetNewPlayerRewardResponse duplicate Code");
            AssertEqual(0, duplicateResponse.RewardGoodsList.Count, "GetNewPlayerRewardResponse duplicate reward count");
            AssertEqual(3, playerCollection.ReplaceOneCalls, "GetNewPlayerRewardRequest total player save count");
            AssertEqual(3, characterCollection.ReplaceOneCalls, "GetNewPlayerRewardRequest total character save count");
            AssertEqual(3, inventoryCollection.ReplaceOneCalls, "GetNewPlayerRewardRequest total inventory save count");
        }

        private static void ValidateNewbieRewardCompatibility()
        {
            using MongoCollectionOverride mongoOverride = MongoCollectionOverride.InstallForDailySignInCompatibility(
                out RecordingMongoCollectionProxy<AscNet.Common.Database.Player> playerCollection,
                out RecordingMongoCollectionProxy<AscNet.Common.Database.Character> characterCollection,
                out RecordingMongoCollectionProxy<AscNet.Common.Database.Inventory> inventoryCollection);
            const long playerId = 88_043;
            AscNet.Common.Database.Player player = CreateDrawCompatibilityPlayer(playerId);
            player.MissionProgress = new AscNet.Common.Database.MissionProgressState
            {
                ClaimedTaskIds = TableReaderV2.Parse<CurrentTaskTable>()
                    .Where(task => task.Type == 71)
                    .OrderBy(task => task.Id)
                    .Take(14)
                    .Select(task => task.Id)
                    .ToList()
            };
            using LoopbackSessionHarness harness = new(
                CreateDrawCompatibilityCharacter(playerId),
                player,
                CreateDrawCompatibilityInventory(playerId, []),
                "newbie-reward-compat-test");
            harness.Session.stage = new AscNet.Common.Database.Stage
            {
                Uid = playerId,
                Stages = new(),
                Course = new(),
                FinishedTasks = new()
            };

            RequestPacketHandlerDelegate handler = GetRegisteredRequestHandler("GetNewbieRewardRequest");
            const int claimPacketId = 13_201;
            handler.Invoke(harness.Session, new Packet.Request
            {
                Id = claimPacketId,
                Name = "GetNewbieRewardRequest",
                Content = [0xC0]
            });
            GetNewbieRewardResponse claimResponse = (GetNewbieRewardResponse)ReadResponsePayload(
                harness,
                claimPacketId,
                nameof(GetNewbieRewardResponse),
                "GetNewbieRewardRequest eligible response",
                typeof(GetNewbieRewardResponse),
                maxPacketsToRead: 16);
            AssertEqual(0, claimResponse.Code, "GetNewbieRewardResponse eligible Code");
            AssertIntegerList([7, 14], claimResponse.NewbieRecvProgress.Select(value => (long)value).ToArray(), "GetNewbieRewardResponse claimed progress");
            AssertIntegerList([7, 14], player.MissionProgress.NewbieRewardRecords.Select(value => (long)value).ToArray(), "GetNewbieRewardRequest persisted progress");
            AssertEqual(2, claimResponse.RewardGoodsList.Count, "GetNewbieRewardResponse reward count");
            AssertEqual(1, playerCollection.ReplaceOneCalls, "GetNewbieRewardRequest player save count");
            AssertEqual(1, characterCollection.ReplaceOneCalls, "GetNewbieRewardRequest character save count");
            AssertEqual(1, inventoryCollection.ReplaceOneCalls, "GetNewbieRewardRequest inventory save count");

            const int duplicatePacketId = 13_202;
            handler.Invoke(harness.Session, new Packet.Request
            {
                Id = duplicatePacketId,
                Name = "GetNewbieRewardRequest",
                Content = [0xC0]
            });
            GetNewbieRewardResponse duplicateResponse = ReadResponsePayload<GetNewbieRewardResponse>(
                harness,
                duplicatePacketId,
                nameof(GetNewbieRewardResponse),
                "GetNewbieRewardRequest duplicate response");
            AssertEqual(20026024, duplicateResponse.Code, "GetNewbieRewardResponse duplicate Code");
            AssertEqual(0, duplicateResponse.RewardGoodsList.Count, "GetNewbieRewardResponse duplicate reward count");

            player.MissionProgress.ClaimedTaskIds = TableReaderV2.Parse<CurrentTaskTable>()
                .Where(task => task.Type == 71)
                .Select(task => task.Id)
                .ToList();
            player.MissionProgress.NewbieRewardRecords = [7, 14, 21, 28, 35, 42, 49];
            RequestPacketHandlerDelegate honorHandler = GetRegisteredRequestHandler("GetNewbieHonorRewardRequest");
            const int honorPacketId = 13_203;
            honorHandler.Invoke(harness.Session, new Packet.Request
            {
                Id = honorPacketId,
                Name = "GetNewbieHonorRewardRequest",
                Content = [0xC0]
            });
            GetNewbieHonorRewardResponse honorResponse = (GetNewbieHonorRewardResponse)ReadResponsePayload(
                harness,
                honorPacketId,
                nameof(GetNewbieHonorRewardResponse),
                "GetNewbieHonorRewardRequest eligible response",
                typeof(GetNewbieHonorRewardResponse),

                maxPacketsToRead: 4);
            AssertEqual(0, honorResponse.Code, "GetNewbieHonorRewardResponse eligible Code");
            AssertEqual(true, player.MissionProgress.NewbieHonorReward, "GetNewbieHonorRewardRequest persisted claim");
            AssertEqual(1, honorResponse.RewardGoodsList.Count, "GetNewbieHonorRewardResponse reward count");
        }

        private static void ValidateActivenessRewardCompatibility()
        {
            using MongoCollectionOverride mongoOverride = MongoCollectionOverride.InstallForShopCompatibility();
            const long playerId = 88_043;
            AscNet.Common.Database.Player player = CreateDrawCompatibilityPlayer(playerId);
            player.PlayerData.DailyActivenessRewardStatus = 0;
            player.PlayerData.WeeklyActivenessRewardStatus = 0;
            AscNet.Common.Database.Inventory inventory = CreateDrawCompatibilityInventory(
                playerId,
                [
                    new Item { Id = AscNet.Common.Database.Inventory.DailyActiveness, Count = 100 },
                    new Item { Id = AscNet.Common.Database.Inventory.WeeklyActiveness, Count = 700 }
                ]);
            using LoopbackSessionHarness harness = new(
                CreateDrawCompatibilityCharacter(playerId),
                player,
                inventory,
                "activeness-reward-compat-test");

            const int dailyPacketId = 13_204;
            InvokeRegisteredRequestHandler(
                "GetActivenessRewardRequest",
                harness.Session,
                dailyPacketId,
                new GetActivenessRewardRequest { RewardType = 1 });
            GetActivenessRewardResponse dailyResponse = (GetActivenessRewardResponse)ReadResponsePayload(
                harness,
                dailyPacketId,
                nameof(GetActivenessRewardResponse),
                "GetActivenessRewardRequest daily response",
                typeof(GetActivenessRewardResponse),
                maxPacketsToRead: 32);
            AssertEqual(0, dailyResponse.Code, "GetActivenessRewardResponse daily Code");
            AssertEqual(13, dailyResponse.RewardGoodsList.Count, "GetActivenessRewardResponse daily reward count");
            AssertEqual(31L, player.PlayerData.DailyActivenessRewardStatus, "GetActivenessRewardRequest daily status");

            const int weeklyPacketId = 13_205;
            InvokeRegisteredRequestHandler(
                "GetActivenessRewardRequest",
                harness.Session,
                weeklyPacketId,
                new GetActivenessRewardRequest { RewardType = 2 });
            GetActivenessRewardResponse weeklyResponse = (GetActivenessRewardResponse)ReadResponsePayload(
                harness,
                weeklyPacketId,
                nameof(GetActivenessRewardResponse),
                "GetActivenessRewardRequest weekly response",
                typeof(GetActivenessRewardResponse),
                maxPacketsToRead: 32);
            AssertEqual(0, weeklyResponse.Code, "GetActivenessRewardResponse weekly Code");
            AssertEqual(4, weeklyResponse.RewardGoodsList.Count, "GetActivenessRewardResponse weekly reward count");
            AssertEqual(3L, player.PlayerData.WeeklyActivenessRewardStatus, "GetActivenessRewardRequest weekly status");

            const int duplicatePacketId = 13_206;
            InvokeRegisteredRequestHandler(
                "GetActivenessRewardRequest",
                harness.Session,
                duplicatePacketId,
                new GetActivenessRewardRequest { RewardType = 1 });
            GetActivenessRewardResponse duplicateResponse = (GetActivenessRewardResponse)ReadResponsePayload(
                harness,
                duplicatePacketId,
                nameof(GetActivenessRewardResponse),
                "GetActivenessRewardRequest duplicate response",
                typeof(GetActivenessRewardResponse),
                maxPacketsToRead: 8);
            AssertEqual(20026012, duplicateResponse.Code, "GetActivenessRewardResponse duplicate Code");
            AssertEqual(0, duplicateResponse.RewardGoodsList.Count, "GetActivenessRewardResponse duplicate reward count");
        }

        private static void ValidateAchievementRewardCompatibility()
        {
            using MongoCollectionOverride mongoOverride = MongoCollectionOverride.InstallForShopCompatibility();
            const long playerId = 88_044;
            long day = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 86_400;
            AscNet.Common.Database.Player player = CreateDrawCompatibilityPlayer(playerId);
            player.PlayerData.Level = 10;
            player.MissionProgress = new AscNet.Common.Database.MissionProgressState
            {
                DailyResetDay = day,
                WeeklyResetWeek = (day + 3) / 7
            };
            using LoopbackSessionHarness harness = new(
                CreateDrawCompatibilityCharacter(playerId),
                player,
                CreateDrawCompatibilityInventory(playerId, []),
                "achievement-reward-compat-test");
            harness.Session.stage = new AscNet.Common.Database.Stage
            {
                Uid = playerId,
                Stages = new(),
                Course = new(),
                FinishedTasks = new()
            };

            const int claimPacketId = 13_207;
            InvokeRegisteredRequestHandler(
                "FinishTaskRequest",
                harness.Session,
                claimPacketId,
                new FinishTaskRequest { TaskId = 3660 });
            FinishTaskResponse claimResponse = (FinishTaskResponse)ReadResponsePayload(
                harness,
                claimPacketId,
                nameof(FinishTaskResponse),
                "Achievement FinishTaskRequest response",
                typeof(FinishTaskResponse),
                maxPacketsToRead: 32);
            AssertEqual(0, claimResponse.Code, "Achievement FinishTaskResponse Code");
            if (claimResponse.RewardGoodsList.Count == 0)
                throw new InvalidDataException("Achievement FinishTaskResponse omitted configured rewards.");
            AssertEqual(true, player.MissionProgress.ClaimedTaskIds.Contains(3660), "Achievement claim persistence");
            LoginTask claimedTask = RequiredStoryLoginTask(BuildTaskData(harness.Session), 3660);
            AssertEqual(4, claimedTask.State, "Achievement claimed task state");

            const int duplicatePacketId = 13_208;
            InvokeRegisteredRequestHandler(
                "FinishTaskRequest",
                harness.Session,
                duplicatePacketId,
                new FinishTaskRequest { TaskId = 3660 });
            FinishTaskResponse duplicateResponse = (FinishTaskResponse)ReadResponsePayload(
                harness,
                duplicatePacketId,
                nameof(FinishTaskResponse),
                "Achievement duplicate FinishTaskRequest response",
                typeof(FinishTaskResponse),
                maxPacketsToRead: 8);
            AssertEqual(20026006, duplicateResponse.Code, "Achievement duplicate FinishTaskResponse Code");
            AssertEqual(0, duplicateResponse.RewardGoodsList.Count, "Achievement duplicate reward count");
        }


        private static void ValidateLoginStartupPushOrder()
        {
            using MongoCollectionOverride mongoOverride = MongoCollectionOverride.InstallForShopCompatibility();
            Type accountModule = RequiredAscNetGameServerType("AscNet.GameServer.Handlers.AccountModule");
            MethodInfo doLogin = RequiredMethod(
                accountModule,
                "DoLogin",
                BindingFlags.Static | BindingFlags.NonPublic,
                [typeof(Session)]);

            const long playerId = 88_003;
            const long defaultChatBoardId = 25_000_001;
            const long existingCurrentChatBoardId = 25_000_007;
            AscNet.Common.Database.Player player = CreateDrawCompatibilityPlayer(playerId);
            player.PlayerData.LastLoginTime = DateTimeOffset.UtcNow.AddDays(-1).ToUnixTimeSeconds();
            AscNet.Common.Database.Character character = CreateDrawCompatibilityCharacter(playerId);
            character.Characters.Add(CreateLoginAccountCompatibilityCharacter(1021001, fashionId: 3021001));

            const int validStartupItemId = AscNet.Common.Database.Inventory.Coin;
            const int invalidStartupItemId = 0;
            const long validStartupItemCount = 12_345;
            AscNet.Common.Database.Inventory inventory = CreateDrawCompatibilityInventory(
                playerId,
                [
                    new Item { Id = validStartupItemId, Count = validStartupItemCount },
                    new Item { Id = invalidStartupItemId, Count = 9_999 }
                ]);
            using LoopbackSessionHarness harness = new(
                character,
                player,
                inventory,
                "login-account-push-order-compat-test");
            harness.Session.stage = CreateLoginAccountCompatibilityStage(playerId);

            doLogin.Invoke(null, [harness.Session]);

            string[] retailCriticalStartupOrderThroughPassport =
            [
                nameof(NotifyWheelchairManualActivity),
                nameof(NotifyLogin),
                nameof(NotifyPayInfo),
                nameof(NotifyMails),
                nameof(NotifyEquipChipGroupList),
                nameof(NotifyEquipChipAutoRecycleSite),
                nameof(NotifyEquipGuideData),
                nameof(NotifyArchiveLoginData),
                "NotifyLoginAwarenessInfo",
                nameof(NotifyChatLoginData),
                nameof(NotifySocialData),
                nameof(NotifyTaskData),
                nameof(NotifyActivenessStatus),
                nameof(NotifyNewPlayerTaskStatus),
                nameof(PurchaseDailyNotify),
                nameof(NotifyPurchaseRecommendConfig),
                "NotifyReviewConfig",
                "NotifyMentorData",
                "NotifyMentorChat",
                "NotifyGuildData",
                nameof(NotifyMails),
                "NotifyWheelchairManualActivityUpdate"
            ];
            string[] purchaseRelatedPushes =
            [
                nameof(PurchaseDailyNotify),
                nameof(NotifyPurchaseRecommendConfig)
            ];

            List<string> startupPushes = [];
            List<Packet.Push> startupPushPackets = [];
            Dictionary<string, Packet.Push> startupPushesByName = new(StringComparer.Ordinal);
            const int maxStartupPushesUntilRetailTail = 192;
            for (int packetIndex = 0;
                packetIndex < maxStartupPushesUntilRetailTail && !startupPushes.Contains("NotifyWheelchairManualActivityUpdate");
                packetIndex++)
            {
                Packet.Push startupPush = ReadStartupPush(harness, $"AccountModule.DoLogin startup push {packetIndex + 1}");
                startupPushes.Add(startupPush.Name);
                startupPushPackets.Add(startupPush);
                startupPushesByName.TryAdd(startupPush.Name, startupPush);
            }

            if (!startupPushes.Contains("NotifyWheelchairManualActivityUpdate"))
                throw new InvalidDataException($"AccountModule.DoLogin startup pushes: expected retail startup tail NotifyWheelchairManualActivityUpdate; observed {DescribePushes(startupPushes)}.");

            JObject versionConfig = JsonSnapshot.LoadObject("Configs/version_config.json");
            string currentDocumentVersion = versionConfig.Properties()
                .MaxBy(entry => Version.Parse(entry.Name))!.Value.Value<string>("DocumentVersion")!;
            if (!startupPushesByName.TryGetValue("NotifyClientVersion", out Packet.Push? versionPush))
                throw new InvalidDataException("AccountModule.DoLogin omitted NotifyClientVersion.");
            JObject versionPayload = JObject.Parse(MessagePackSerializer.ConvertToJson(versionPush.Content));
            AssertEqual(currentDocumentVersion, versionPayload.Value<string>("Version"),
                "NotifyClientVersion uses the shared EN default for a session that never handshook (per-session regions are covered by ClientVersionRequest compatibility)");
            AssertEqual(false, versionPayload.Value<bool>("KickOut"), "NotifyClientVersion does not eject older clients");

            AssertPushSubsequence(
                startupPushes,
                retailCriticalStartupOrderThroughPassport,
                "AccountModule.DoLogin retail-critical startup order");
            // The fixture player (level 80) satisfies FunctionalOpen 1302, so login pushes the persisted board.
            AssertEqual(true, startupPushesByName.TryGetValue(nameof(NotifyMaintainerActionData), out Packet.Push? maintainerPush),
                "AccountModule.DoLogin pushes Maintainer Action data for an eligible player");
            NotifyMaintainerActionData maintainerBoard = MessagePackSerializer.Deserialize<NotifyMaintainerActionData>(maintainerPush!.Content);
            AssertEqual(TableReaderV2.Parse<AscNet.Table.V2.share.fuben.maintaineraction.MaintainerActionConfigTable>().Single().NodeCount + 1,
                maintainerBoard.Nodes.Count, "AccountModule.DoLogin Maintainer Action board shape");
            AssertEqual(true, startupPushes.IndexOf(nameof(NotifyMaintainerActionData)) > startupPushes.IndexOf(nameof(NotifyCerberusGameData)),
                "AccountModule.DoLogin Maintainer Action data follows Cerberus data");
            int guildDormPlayerDataIndex = RequiredPushIndex(
                startupPushes,
                "NotifyGuildDormPlayerData",
                0,
                "AccountModule.DoLogin chat-board predecessor");
            int chatBoardLoginDataIndex = RequiredPushIndex(
                startupPushes,
                nameof(NotifyChatBoardLoginData),
                0,
                "AccountModule.DoLogin NotifyChatBoardLoginData startup push");
            if (chatBoardLoginDataIndex <= guildDormPlayerDataIndex)
                throw new InvalidDataException($"AccountModule.DoLogin startup pushes: expected {nameof(NotifyChatBoardLoginData)} after NotifyGuildDormPlayerData; observed {DescribePushes(startupPushes)}.");

            NotifyLoginMailCollectionBoxData startupMailCollection =
                DeserializeStartupPush<NotifyLoginMailCollectionBoxData>(
                    startupPushesByName,
                    nameof(NotifyLoginMailCollectionBoxData),
                    "AccountModule.DoLogin NotifyLoginMailCollectionBoxData startup payload");
            AssertEqual(TableReaderV2.Parse<AscNet.Table.V2.share.mailcollectionbox.MailCollectionBoxActivityTable>()
                .Count(activity => CollectionMiscModule.IsFavoriteMailActivityOpen(activity, DateTimeOffset.UtcNow)),
                startupMailCollection.OpenActivityIds.Count,
                "AccountModule.DoLogin mail collection-box open activities");
            AssertEqual(0, startupMailCollection.MailCollectionBoxDataDb.ReceivedFavoriteMailIds.Count,
                "AccountModule.DoLogin mail collection-box favorite state");

            NotifyLogin startupLogin = DeserializeStartupPush<NotifyLogin>(
                startupPushesByName,
                nameof(NotifyLogin),
                "AccountModule.DoLogin NotifyLogin startup payload");
            AssertClientItemList(
                startupLogin.ItemList,
                validStartupItemId,
                validStartupItemCount,
                invalidStartupItemId,
                "AccountModule.DoLogin NotifyLogin.ItemList");
            AssertIntegerList(
                [101, 102, 103, 104, 1, 105, 2, 3, 111, 106, 4, 5, 107, 108, 6, 7, 8, 9, 109,
                    10, 11, 112, 12, 110, 14, 19, 25, 18, 20, 22, 24, 555, 21, 23, 599, 600,
                    3108, 4108, 557, 558, 601, 602, 603, 604, 605, 556, 606, 607, 608, 609],
                startupLogin.PlayerData.Communications,
                "AccountModule.DoLogin NotifyLogin.PlayerData.Communications retail defaults");
            AssertEqual(0, startupLogin.PlayerData.Marks.Count,
                "AccountModule.DoLogin NotifyLogin.PlayerData.Marks starts empty");
            AssertIntegerList(
                [8001],
                startupLogin.PlayerData.ShieldFuncList.Cast<object>().Select(value => Convert.ToInt64(value)).ToArray(),
                "AccountModule.DoLogin NotifyLogin.PlayerData.ShieldFuncList retail defaults");

            if (startupLogin.FubenMainLine2Data is FubenMainLine2Data startupMainLine2Data)
            {
                if (startupMainLine2Data.LastPassStage.ContainsKey(1041))
                    throw new InvalidDataException("AccountModule.DoLogin NotifyLogin.FubenMainLine2Data: current event startup must not seed Homeward/MainLine2 chapter 1041 LastPassStage.");
                if (startupMainLine2Data.MainDatas.Any(mainData => mainData.Id == 1041))
                    throw new InvalidDataException("AccountModule.DoLogin NotifyLogin.FubenMainLine2Data: current event startup must not seed Homeward/MainLine2 chapter 1041 MainDatas.");
                if (startupMainLine2Data.ChapterDatas.Any(chapterData => chapterData.Id == 1041))
                    throw new InvalidDataException("AccountModule.DoLogin NotifyLogin.FubenMainLine2Data: current event startup must not seed Homeward/MainLine2 chapter 1041 ChapterDatas.");
                if (startupMainLine2Data.LastExhibitionChapterId == 61)
                    throw new InvalidDataException("AccountModule.DoLogin NotifyLogin.FubenMainLine2Data: current event startup must not seed Homeward/MainLine2 exhibition chapter 61.");
            }

            if (startupLogin.TimeLimitCtrlConfigList is null
                || startupLogin.TimeLimitCtrlConfigList.Count < 2
                || startupLogin.FunctionOpenTimeConfigList.Any(mapping =>
                    !startupLogin.TimeLimitCtrlConfigList.Any(control => control.Id == mapping.TimeId)
                    || mapping.TimeId == 20000))
            {
                throw new InvalidDataException("AccountModule.DoLogin must only emit function-time mappings backed by emitted time controls.");
            }

            NotifyArchiveLoginData startupArchiveLoginData = DeserializeStartupPush<NotifyArchiveLoginData>(
                startupPushesByName,
                nameof(NotifyArchiveLoginData),
                "AccountModule.DoLogin NotifyArchiveLoginData startup payload");
            AssertIntegerList(
                Enumerable.Range(1, 32).Select(id => (long)id).ToArray(),
                startupArchiveLoginData.UnlockComics.Select(id => (long)id).ToArray(),
                "AccountModule.DoLogin NotifyArchiveLoginData.UnlockComics captured retail defaults");
            NotifyFunctionalEntranceData startupFunctionalEntranceData = DeserializeStartupPush<NotifyFunctionalEntranceData>(
                startupPushesByName,
                nameof(NotifyFunctionalEntranceData),
                "AccountModule.DoLogin NotifyFunctionalEntranceData startup payload");
            // Acknowledged entrance red points are persisted per player (FunctionalEntranceRedPointNumUpdateRequest);
            // this fresh fixture has acknowledged none, so the entrance still shows its red point.
            AssertIntegerDictionary(
                new Dictionary<int, int>(),
                startupFunctionalEntranceData.RedPointDatas,
                "AccountModule.DoLogin NotifyFunctionalEntranceData.RedPointDatas functional entrance redpoint");

            AscNet.GameServer.Handlers.NotifyWorldChat startupWorldChat = DeserializeStartupPush<AscNet.GameServer.Handlers.NotifyWorldChat>(
                startupPushesByName,
                nameof(AscNet.GameServer.Handlers.NotifyWorldChat),
                "AccountModule.DoLogin NotifyWorldChat startup payload");
            AssertWorldChatSeed(startupWorldChat, "AccountModule.DoLogin NotifyWorldChat startup seed");

            JObject calendarPayload = DeserializeStartupPushMap(
                startupPushesByName,
                "NotifyNewActivityCalendarData",
                "AccountModule.DoLogin NotifyNewActivityCalendarData startup payload");
            long calendarNow = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            IReadOnlyList<long> openCalendarActivityIds = RequiredIntegerArray(
                calendarPayload,
                "OpenActivityIds",
                "AccountModule.DoLogin NotifyNewActivityCalendarData startup payload");
            if (openCalendarActivityIds.Distinct().Count() != openCalendarActivityIds.Count)
                throw new InvalidDataException("AccountModule.DoLogin emitted duplicate calendar activities.");
            long[] expectedOpenCalendarIds = TableReaderV2.Parse<NewActivityCalendarActivityTable>()
                .Where(activity => ActivityScheduleService.IsOpen(activity.MainTimeId,
                    DateTimeOffset.FromUnixTimeSeconds(calendarNow)))
                .OrderBy(activity => activity.ActivityId)
                .Select(activity => (long)activity.ActivityId)
                .ToArray();
            AssertIntegerList(expectedOpenCalendarIds, openCalendarActivityIds.ToArray(),
                "AccountModule.DoLogin calendar activities match current authored windows");
            Dictionary<int, NewActivityCalendarActivityTable> calendarRows = TableReaderV2.Parse<NewActivityCalendarActivityTable>()
                .ToDictionary(activity => activity.ActivityId);
            foreach (long activityId in openCalendarActivityIds)
            {
                if (!calendarRows.TryGetValue(checked((int)activityId), out NewActivityCalendarActivityTable? activity)
                    || !ActivityScheduleService.TryGet(activity.MainTimeId, out ActivityScheduleEntry schedule)
                    || (schedule.StartTime != 0 && calendarNow < schedule.StartTime)
                    || (schedule.EndTime != 0 && calendarNow >= schedule.EndTime))
                    throw new InvalidDataException($"AccountModule.DoLogin emitted unavailable calendar activity {activityId}.");
            }
            AssertEqual(
                "CurrentGuildBossEndTime,NewActivityCalendarData,OpenActivityIds",
                string.Join(',', calendarPayload.Properties().Select(property => property.Name).Order(StringComparer.Ordinal)),
                "AccountModule.DoLogin NotifyNewActivityCalendarData exact top-level keys");
            JObject calendarData = RequiredValue<JObject>(
                calendarPayload,
                "NewActivityCalendarData",
                JTokenType.Object,
                "AccountModule.DoLogin NotifyNewActivityCalendarData startup payload");
            AssertEqual(
                "TimeLimitActivityInfos,WeekActivityInfos",
                string.Join(',', calendarData.Properties().Select(property => property.Name).Order(StringComparer.Ordinal)),
                "AccountModule.DoLogin NotifyNewActivityCalendarData exact nested keys");
            JArray timeLimitInfos = RequiredValue<JArray>(
                calendarData,
                "TimeLimitActivityInfos",
                JTokenType.Array,
                "AccountModule.DoLogin NotifyNewActivityCalendarData startup payload");
            HashSet<long> openCalendarIdSet = openCalendarActivityIds.ToHashSet();
            foreach (JToken entry in timeLimitInfos)
            {
                if (entry is not JObject info)
                    throw new InvalidDataException("AccountModule.DoLogin NotifyNewActivityCalendarData TimeLimitActivityInfos entry must be an object.");
                long entryActivityId = RequiredValue<long>(info, "ActivityId", JTokenType.Integer,
                    "AccountModule.DoLogin NotifyNewActivityCalendarData TimeLimitActivityInfos entry");
                AssertEqual(true, openCalendarIdSet.Contains(entryActivityId),
                    $"AccountModule.DoLogin NotifyNewActivityCalendarData TimeLimitActivityInfos ActivityId {entryActivityId} is open");
                JArray periodInfos = RequiredValue<JArray>(info, "PeriodInfos", JTokenType.Array,
                    $"AccountModule.DoLogin NotifyNewActivityCalendarData TimeLimitActivityInfos[{entryActivityId}]");
                AssertEqual(true, periodInfos.Count > 0,
                    $"AccountModule.DoLogin NotifyNewActivityCalendarData TimeLimitActivityInfos[{entryActivityId}] has PeriodInfos");
                foreach (JToken periodToken in periodInfos)
                {
                    if (periodToken is not JObject periodObj)
                        throw new InvalidDataException("AccountModule.DoLogin NotifyNewActivityCalendarData PeriodInfos entry must be an object.");
                    _ = RequiredValue<long>(periodObj, "PeriodId", JTokenType.Integer,
                        $"AccountModule.DoLogin NotifyNewActivityCalendarData PeriodInfos[{entryActivityId}]");
                    _ = RequiredValue<JArray>(periodObj, "GotRewards", JTokenType.Array,
                        $"AccountModule.DoLogin NotifyNewActivityCalendarData PeriodInfos[{entryActivityId}]");
                }
            }

            JObject manualPayload = DeserializeStartupPushMap(
                startupPushesByName,
                "NotifyWheelchairManualActivity",
                "AccountModule.DoLogin NotifyWheelchairManualActivity startup payload");
            int manualPlanId = RequiredValue<int>(manualPayload, "PlanId", JTokenType.Integer,
                "AccountModule.DoLogin manual phase");
            AssertEqual(true, TableReaderV2.Parse<AscNet.Table.V2.share.wheelchairmanual.WheelchairManualBattlePassPlanTable>()
                .Single(plan => plan.Id == manualPlanId).TaskIds.Contains(8010),
                "AccountModule.DoLogin manual phase exposes guide task 8010");
            int manualActivityId = RequiredValue<int>(manualPayload, "ActivityId", JTokenType.Integer,
                "AccountModule.DoLogin manual activity before login-complete");
            AssertEqual(true, TableReaderV2.Parse<AscNet.Table.V2.share.wheelchairmanual.WheelchairManualActivityTable>()
                .Single(activity => activity.Id == manualActivityId).PlanIds.Contains(manualPlanId),
                "AccountModule.DoLogin seeds an active manual phase before login-complete");
            int earlyManualIndex = RequiredPushIndex(startupPushes, nameof(NotifyWheelchairManualActivity), 0,
                "AccountModule.DoLogin manual cache seed");
            int notifyLoginIndex = RequiredPushIndex(startupPushes, nameof(NotifyLogin), 0,
                "AccountModule.DoLogin synchronous login-complete event");
            AssertEqual(notifyLoginIndex - 1, earlyManualIndex,
                "AccountModule.DoLogin seeds the manual immediately before login-complete");
            int lateManualIndex = RequiredPushIndex(startupPushes, nameof(NotifyWheelchairManualActivity),
                notifyLoginIndex + 1, "AccountModule.DoLogin post-cache manual refresh");
            AssertPushSubsequence(startupPushes,
                [nameof(NotifyLogin), nameof(NotifyPurchaseRecommendConfig), nameof(NotifyFunctionalEntranceData),
                    nameof(NotifyWheelchairManualActivity), nameof(NotifyWheelchairManualActivityUpdate)],
                "AccountModule.DoLogin refreshes manual dependent queries after login caches");
            JObject lateManualPayload = JObject.Parse(MessagePackSerializer.ConvertToJson(startupPushPackets[lateManualIndex].Content));
            foreach (string field in new[] { "ActivityId", "PlanId", "BpLevel", "IsSeniorManualUnlock",
                "GetRewardPlanIds", "GetRewardManualRewardIds", "FinishStageIds", "OpenActivityIds" })
                AssertEqual(true, manualPayload[field] is not null
                    && JToken.DeepEquals(manualPayload[field], lateManualPayload[field]),
                    $"AccountModule.DoLogin late manual refresh preserves seeded {field}");
            AssertEqual(
                RequiredValue<long>(calendarPayload, "CurrentGuildBossEndTime", JTokenType.Integer, "AccountModule.DoLogin NotifyNewActivityCalendarData startup payload"),
                RequiredValue<long>(manualPayload, "CurrentGuildBossEndTime", JTokenType.Integer, "AccountModule.DoLogin NotifyWheelchairManualActivity startup payload"),
                "AccountModule.DoLogin calendar and wheelchair guild boss boundary");

            JObject activityDrawListPayload = DeserializeStartupPushMap(
                startupPushesByName,
                nameof(NotifyActivityDrawList),
                "AccountModule.DoLogin NotifyActivityDrawList startup payload");
            JObject activityDrawGroupCountPayload = DeserializeStartupPushMap(
                startupPushesByName,
                nameof(NotifyActivityDrawGroupCount),
                "AccountModule.DoLogin NotifyActivityDrawGroupCount startup payload");
            AssertEqual("DrawIdList", string.Join(',', activityDrawListPayload.Properties().Select(property => property.Name)), "AccountModule.DoLogin NotifyActivityDrawList exact key");
            AssertEqual("Count", string.Join(',', activityDrawGroupCountPayload.Properties().Select(property => property.Name)), "AccountModule.DoLogin NotifyActivityDrawGroupCount exact key");
            int activityDrawListIndex = RequiredPushIndex(startupPushes, nameof(NotifyActivityDrawList), 0, "AccountModule.DoLogin activity draw list startup push");
            int activityDrawCountIndex = RequiredPushIndex(startupPushes, nameof(NotifyActivityDrawGroupCount), activityDrawListIndex + 1, "AccountModule.DoLogin activity draw count startup push");
            if (activityDrawCountIndex != activityDrawListIndex + 1)
                throw new InvalidDataException("AccountModule.DoLogin activity draw pushes must be adjacent.");
            int fashionIndex = FindPushIndex(startupPushes, nameof(NotifyFashionStoryData), 0);
            bool fashionAuthorized = player.FashionStory?.AuthorizedActivityId is > 0;
            AssertEqual(fashionAuthorized, fashionIndex >= 0,
                "AccountModule.DoLogin emits FashionStory only for a currently authorized activity");
            if (fashionIndex < 0 && player.FashionStory?.AuthorizedTimeIds.Count > 0)
                throw new InvalidDataException("AccountModule.DoLogin retained expired FashionStory authorization.");
            if (fashionIndex >= 0)
            {
                if (fashionIndex <= activityDrawCountIndex)
                    throw new InvalidDataException("AccountModule.DoLogin FashionStory precedes activity draw pushes.");
                JObject fashion = DeserializeStartupPushMap(startupPushesByName,
                    nameof(NotifyFashionStoryData), "AccountModule.DoLogin authorized FashionStory");
                int fashionActivityId = RequiredValue<int>(fashion, "ActivityId", JTokenType.Integer,
                    "AccountModule.DoLogin authorized FashionStory");
                AssertEqual(player.FashionStory!.AuthorizedActivityId, fashionActivityId,
                    "AccountModule.DoLogin FashionStory reflects authorized activity");
                AscNet.Table.V2.share.fuben.fashionstory.FashionStoryTable? authored =
                    TableReaderV2.Parse<AscNet.Table.V2.share.fuben.fashionstory.FashionStoryTable>()
                        .FirstOrDefault(activity => activity.Id == fashionActivityId);
                if (authored?.TimeId is not int fashionTimeId
                    || !ActivityScheduleService.IsOpen(fashionTimeId, DateTimeOffset.UtcNow))
                    throw new InvalidDataException("AccountModule.DoLogin emitted an expired FashionStory activity.");
            }

            AssertStartupPayloadMapContainsKeys(
                startupPushesByName,
                "NotifyWheelchairManualActivityUpdate",
                "AccountModule.DoLogin NotifyWheelchairManualActivityUpdate startup payload",
                "UpdateTimeLimitActivityInfos",
                "UpdateWeekActivityInfos",
                "CurrentGuildBossEndTime");

            JObject accumulatedPayPayload = DeserializeStartupPushMap(
                startupPushesByName,
                nameof(NotifyAccumulatedPayData),
                "AccountModule.DoLogin NotifyAccumulatedPayData startup payload");
            AssertEqual(1L, RequiredValue<long>(accumulatedPayPayload, "PayId", JTokenType.Integer, "AccountModule.DoLogin NotifyAccumulatedPayData startup payload"), "AccountModule.DoLogin NotifyAccumulatedPayData.PayId");
            AssertEqual(0d, RequiredNumericValue(accumulatedPayPayload, "PayMoney", "AccountModule.DoLogin NotifyAccumulatedPayData startup payload"), "AccountModule.DoLogin NotifyAccumulatedPayData.PayMoney fresh-account total");
            AssertEmptyJsonArray(accumulatedPayPayload, "PayRewardIds", "AccountModule.DoLogin NotifyAccumulatedPayData startup payload");
            AssertEmptyJsonArray(accumulatedPayPayload, "ExtraPayRewardIds", "AccountModule.DoLogin NotifyAccumulatedPayData startup payload");

            JObject accumulateExpendPayload = DeserializeStartupPushMap(
                startupPushesByName,
                "NotifyAccumulateExpendData",
                "AccountModule.DoLogin NotifyAccumulateExpendData startup payload");
            AssertEqual(8L, RequiredValue<long>(accumulateExpendPayload, "ActivityId", JTokenType.Integer, "AccountModule.DoLogin NotifyAccumulateExpendData startup payload"), "AccountModule.DoLogin NotifyAccumulateExpendData.ActivityId");

            JObject festivalPayload = DeserializeStartupPushMap(
                startupPushesByName,
                nameof(NotifyFestivalData),
                "AccountModule.DoLogin NotifyFestivalData startup payload");
            JArray festivalInfos = (JArray)RequiredToken(festivalPayload, "FestivalInfos", JTokenType.Array, "AccountModule.DoLogin NotifyFestivalData startup payload");
            foreach (JObject festivalInfo in festivalInfos.OfType<JObject>())
                foreach (JObject stageInfo in ((JArray)RequiredToken(festivalInfo, "StageInfos", JTokenType.Array, "AccountModule.DoLogin NotifyFestivalData.FestivalInfos")).OfType<JObject>())
                    AssertEqual(true, harness.Session.stage.Stages.TryGetValue(stageInfo.Value<long>("Id"), out StageDatum? festivalStage) && festivalStage.Passed,
                        $"AccountModule.DoLogin NotifyFestivalData lists only player-passed stage {stageInfo.Value<long>("Id")}");

            JObject game2048Payload = DeserializeStartupPushMap(
                startupPushesByName,
                "NotifyGame2048DataDb",
                "AccountModule.DoLogin NotifyGame2048DataDb startup payload");
            JObject game2048Data = RequiredObject(game2048Payload, "Game2048DataDb", "AccountModule.DoLogin NotifyGame2048DataDb startup payload");
            AssertEqual(0L, RequiredValue<long>(game2048Data, "ActivityId", JTokenType.Integer, "AccountModule.DoLogin NotifyGame2048DataDb.Game2048DataDb startup payload"), "AccountModule.DoLogin NotifyGame2048DataDb.Game2048DataDb.ActivityId");

            JObject collectionPayload = DeserializeStartupPushMap(
                startupPushesByName,
                "NotifyGameCollectionData",
                "AccountModule.DoLogin NotifyGameCollectionData startup payload");
            JObject collectionData = RequiredObject(collectionPayload, "GameCollectionData", "AccountModule.DoLogin NotifyGameCollectionData startup payload");
            AssertEqual(1L, RequiredValue<long>(collectionData, "ActivityId", JTokenType.Integer, "AccountModule.DoLogin NotifyGameCollectionData.GameCollectionData startup payload"), "AccountModule.DoLogin NotifyGameCollectionData.GameCollectionData.ActivityId");

            JObject minerPayload = DeserializeStartupPushMap(
                startupPushesByName,
                "NotifyGoldenMinerGameInfo",
                "AccountModule.DoLogin NotifyGoldenMinerGameInfo startup payload");
            JObject minerStageData = RequiredObject(minerPayload, "StageDataDb", "AccountModule.DoLogin NotifyGoldenMinerGameInfo startup payload");
            AssertEqual(0L, RequiredValue<long>(minerStageData, "ActivityId", JTokenType.Integer, "AccountModule.DoLogin NotifyGoldenMinerGameInfo.StageDataDb startup payload"), "AccountModule.DoLogin NotifyGoldenMinerGameInfo.StageDataDb.ActivityId");
            AssertEqual(0L, RequiredValue<long>(minerStageData, "StageScores", JTokenType.Integer, "AccountModule.DoLogin NotifyGoldenMinerGameInfo.StageDataDb startup payload"), "AccountModule.DoLogin NotifyGoldenMinerGameInfo.StageDataDb.StageScores fresh-account score");
            AssertEqual(0L, RequiredValue<long>(minerStageData, "TotalPlayCount", JTokenType.Integer, "AccountModule.DoLogin NotifyGoldenMinerGameInfo.StageDataDb startup payload"), "AccountModule.DoLogin NotifyGoldenMinerGameInfo.StageDataDb.TotalPlayCount fresh-account play count");
            AssertEmptyJsonArray(minerStageData, "CharacterDbs", "AccountModule.DoLogin NotifyGoldenMinerGameInfo.StageDataDb startup payload");
            AssertEmptyJsonArray(minerStageData, "FinishStageId", "AccountModule.DoLogin NotifyGoldenMinerGameInfo.StageDataDb startup payload");

            JObject turntablePayload = DeserializeStartupPushMap(
                startupPushesByName,
                "NotifyTurntableData",
                "AccountModule.DoLogin NotifyTurntableData startup payload");
            JObject turntableData = RequiredObject(turntablePayload, "TurntableData", "AccountModule.DoLogin NotifyTurntableData startup payload");
            AssertEqual(4L, RequiredValue<long>(turntableData, "ActivityId", JTokenType.Integer, "AccountModule.DoLogin NotifyTurntableData.TurntableData startup payload"), "AccountModule.DoLogin NotifyTurntableData.TurntableData.ActivityId");
            AssertEqual(0L, RequiredValue<long>(turntableData, "AccumulateDrawNum", JTokenType.Integer, "AccountModule.DoLogin NotifyTurntableData.TurntableData startup payload"), "AccountModule.DoLogin NotifyTurntableData.TurntableData.AccumulateDrawNum fresh-account spins");
            AssertEmptyJsonArray(turntableData, "GainRewardInfos", "AccountModule.DoLogin NotifyTurntableData.TurntableData startup payload");
            AssertEmptyJsonArray(turntableData, "GainRecords", "AccountModule.DoLogin NotifyTurntableData.TurntableData startup payload");
            AssertEmptyJsonArray(turntableData, "GainAccumulateRewardIndexs", "AccountModule.DoLogin NotifyTurntableData.TurntableData startup payload");

            Dictionary<long, JObject> startupTasksById = DeserializeStartupTasksById(
                startupPushPackets,
                "AccountModule.DoLogin startup NotifyTask packets");
            foreach (long requiredRetroArcadeTaskId in new long[] { 78020, 86513, 85951, 990000, 990050, 990101 })
            {
                AssertStartupTasksContainFreshTask(
                    startupTasksById,
                    requiredRetroArcadeTaskId,
                    "AccountModule.DoLogin startup Retro Arcade NotifyTask gate batches");
            }
            AssertStartupPayloadMapContainsKeys(
                startupPushesByName,
                nameof(NotifyChatBoardLoginData),
                "AccountModule.DoLogin NotifyChatBoardLoginData startup payload",
                nameof(NotifyChatBoardLoginData.CurrentChatBoardId),
                nameof(NotifyChatBoardLoginData.ChatBoards));
            NotifyChatBoardLoginData startupChatBoardLoginData = DeserializeStartupPush<NotifyChatBoardLoginData>(
                startupPushesByName,
                nameof(NotifyChatBoardLoginData),
                "AccountModule.DoLogin NotifyChatBoardLoginData startup payload");
            AssertChatBoardLoginData(
                startupChatBoardLoginData,
                defaultChatBoardId,
                defaultChatBoardId,
                "AccountModule.DoLogin sparse-player NotifyChatBoardLoginData startup payload");
            AssertEqual(defaultChatBoardId, player.PlayerData.CurrentChatBoardId, "AccountModule.DoLogin sparse-player CurrentChatBoardId default persistence");

            AssertStartupPayloadMapContainsKeys(
                startupPushesByName,
                "NotifyLoginAwarenessInfo",
                "AccountModule.DoLogin NotifyLoginAwarenessInfo startup payload",
                "AwarenessInfo");
            AssertStartupPayloadMapContainsKeys(
                startupPushesByName,
                "NotifyExperimentData",
                "AccountModule.DoLogin NotifyExperimentData startup payload",
                "FinishIds",
                "ExperimentInfos");
            AssertStartupPayloadMapContainsKeys(
                startupPushesByName,
                nameof(NotifyFubenBossSingleData),
                "AccountModule.DoLogin NotifyFubenBossSingleData startup payload",
                "FubenBossSingleData",
                "BossListDict");
            AscNet.Table.V2.share.passport.PassportActivityTable? openPassport =
                TableReaderV2.Parse<AscNet.Table.V2.share.passport.PassportActivityTable>()
                    .Where(activity => activity.TimeId is > 0
                        && ActivityScheduleService.IsOpen(activity.TimeId.Value, DateTimeOffset.UtcNow))
                    .OrderByDescending(activity => activity.Id)
                    .FirstOrDefault();
            int passportBaseIndex = FindPushIndex(startupPushes, nameof(NotifyPassportBaseInfo), 0);
            int passportDataIndex = FindPushIndex(startupPushes, nameof(NotifyPassportData), 0);
            if (openPassport is null)
            {
                if (passportBaseIndex >= 0 || passportDataIndex >= 0)
                    throw new InvalidDataException("AccountModule.DoLogin emitted expired Passport pushes.");
            }
            else
            {
                if (passportBaseIndex < 0 || passportDataIndex <= passportBaseIndex)
                    throw new InvalidDataException($"AccountModule.DoLogin omitted or misordered active Passport pushes: {DescribePushes(startupPushes)}.");
                AssertStartupPayloadMapContainsKeys(
                    startupPushesByName,
                    nameof(NotifyPassportData),
                    "AccountModule.DoLogin active Passport startup payload",
                    "ActivityId",
                    "Level",
                    "PassportInfos",
                    "LastTimeBaseInfo",
                    "IsGetSupplyReward",
                    "IsActivateRegressionTask",
                    "IsActivateNewbieTask");
                AssertEqual(openPassport.Id,
                    RequiredValue<int>(DeserializeStartupPushMap(startupPushesByName,
                        nameof(NotifyPassportData), "AccountModule.DoLogin active Passport"), "ActivityId",
                        JTokenType.Integer, "AccountModule.DoLogin active Passport"),
                    "AccountModule.DoLogin Passport uses currently open authored season");
            }

            AssertForbiddenStartupPushesAbsent(
                startupPushes,
                [nameof(NotifyItemDataList), nameof(NotifyStageData), nameof(NotifyCharacterDataList), "NotifyPassportAutoGetTaskReward", "NotifyClientShieldFunction", "NotifyClientFunctionOpenConfig"],
                "AccountModule.DoLogin retail startup pushes");

            int purchasePredecessorIndex = RequiredPushIndex(startupPushes, nameof(NotifyNewPlayerTaskStatus), 0, "AccountModule.DoLogin purchase predecessor");
            foreach (string purchaseRelatedPush in purchaseRelatedPushes)
            {
                int purchaseRelatedPushIndex = RequiredPushIndex(startupPushes, purchaseRelatedPush, 0, "AccountModule.DoLogin purchase-related push");
                if (purchaseRelatedPushIndex <= purchasePredecessorIndex)
                    throw new InvalidDataException($"AccountModule.DoLogin startup pushes: expected {purchaseRelatedPush} only after {nameof(NotifyNewPlayerTaskStatus)}; observed {DescribePushes(startupPushes)}.");
            }

            List<string> remainingSynchronousPushes = DrainAvailablePushNames(
                harness,
                "AccountModule.DoLogin remaining synchronous startup packet");
            if (remainingSynchronousPushes.Count > 0)
                throw new InvalidDataException($"AccountModule.DoLogin startup pushes: expected no synchronous post-startup packets after NotifyWheelchairManualActivityUpdate; observed {DescribePushes(remainingSynchronousPushes)}.");

            Thread.Sleep(1_000);
            List<string> latePushes = DrainAvailablePushNames(
                harness,
                "AccountModule.DoLogin delayed post-startup packet");
            if (latePushes.Count > 0)
                throw new InvalidDataException($"AccountModule.DoLogin startup pushes: expected no delayed post-login replay after synchronous startup completed; observed {DescribePushes(latePushes)}.");

            AscNet.Common.Database.Player existingChatBoardPlayer = CreateDrawCompatibilityPlayer(playerId + 1);
            existingChatBoardPlayer.PlayerData.CurrentChatBoardId = existingCurrentChatBoardId;
            existingChatBoardPlayer.PlayerData.LastLoginTime = DateTimeOffset.UtcNow.AddDays(-1).ToUnixTimeSeconds();
            AscNet.Common.Database.Character existingChatBoardCharacter = CreateDrawCompatibilityCharacter(playerId + 1);
            existingChatBoardCharacter.Characters.Add(CreateLoginAccountCompatibilityCharacter(1021001, fashionId: 3021001));
            using LoopbackSessionHarness existingChatBoardHarness = new(
                existingChatBoardCharacter,
                existingChatBoardPlayer,
                CreateDrawCompatibilityInventory(playerId + 1, []),
                "login-account-existing-chat-board-compat-test");
            existingChatBoardHarness.Session.stage = CreateLoginAccountCompatibilityStage(playerId + 1);

            doLogin.Invoke(null, [existingChatBoardHarness.Session]);
            Dictionary<string, Packet.Push> existingChatBoardStartupPushesByName = ReadStartupPushesByNameUntil(
                existingChatBoardHarness,
                nameof(NotifyChatBoardLoginData),
                maxStartupPushesUntilRetailTail,
                "AccountModule.DoLogin existing-chat-board startup pushes");
            NotifyChatBoardLoginData existingChatBoardLoginData = DeserializeStartupPush<NotifyChatBoardLoginData>(
                existingChatBoardStartupPushesByName,
                nameof(NotifyChatBoardLoginData),
                "AccountModule.DoLogin existing-chat-board NotifyChatBoardLoginData startup payload");
            AssertChatBoardLoginData(
                existingChatBoardLoginData,
                existingCurrentChatBoardId,
                defaultChatBoardId,
                "AccountModule.DoLogin existing CurrentChatBoardId NotifyChatBoardLoginData startup payload");
            AssertEqual(existingCurrentChatBoardId, existingChatBoardPlayer.PlayerData.CurrentChatBoardId, "AccountModule.DoLogin existing CurrentChatBoardId preservation");

            static List<string> DrainAvailablePushNames(LoopbackSessionHarness harness, string name)
            {
                List<string> pushNames = [];
                int packetIndex = 0;
                while (harness.TryReadAvailablePacket($"{name} {packetIndex + 1}", out Packet packet))
                {
                    AssertEqual(Packet.ContentType.Push, packet.Type, $"{name} {packetIndex + 1} packet type");
                    Packet.Push push = MessagePackSerializer.Deserialize<Packet.Push>(packet.Content);
                    pushNames.Add(push.Name);
                    packetIndex++;
                }

                return pushNames;
            }

            static void AssertPushSubsequence(IReadOnlyList<string> pushNames, IReadOnlyList<string> expectedOrder, string name)
            {
                int searchStart = 0;
                foreach (string expectedPushName in expectedOrder)
                {
                    int actualIndex = RequiredPushIndex(pushNames, expectedPushName, searchStart, name);
                    searchStart = actualIndex + 1;
                }
            }

            static int RequiredPushIndex(IReadOnlyList<string> pushNames, string expectedPushName, int searchStart, string name)
            {
                int index = FindPushIndex(pushNames, expectedPushName, searchStart);
                if (index < 0)
                    throw new InvalidDataException($"{name}: expected {expectedPushName} at or after startup push {searchStart + 1}; observed {DescribePushes(pushNames)}.");

                return index;
            }

            static int FindPushIndex(IReadOnlyList<string> pushNames, string expectedPushName, int searchStart)
            {
                for (int index = Math.Max(0, searchStart); index < pushNames.Count; index++)
                {
                    if (pushNames[index] == expectedPushName)
                        return index;
                }

                return -1;
            }

            static Dictionary<string, Packet.Push> ReadStartupPushesByNameUntil(
                LoopbackSessionHarness harness,
                string requiredPushName,
                int maxStartupPushes,
                string name)
            {
                List<string> pushNames = [];
                Dictionary<string, Packet.Push> pushesByName = new(StringComparer.Ordinal);
                for (int packetIndex = 0;
                    packetIndex < maxStartupPushes && !pushNames.Contains(requiredPushName);
                    packetIndex++)
                {
                    Packet.Push startupPush = ReadStartupPush(harness, $"{name} {packetIndex + 1}");
                    pushNames.Add(startupPush.Name);
                    pushesByName.TryAdd(startupPush.Name, startupPush);
                }

                if (!pushNames.Contains(requiredPushName))
                    throw new InvalidDataException($"{name}: expected {requiredPushName}; observed {DescribePushes(pushNames)}.");

                return pushesByName;
            }

            static JObject DeserializeStartupPushMap(
                IReadOnlyDictionary<string, Packet.Push> startupPushesByName,
                string pushName,
                string name)
            {
                if (!startupPushesByName.TryGetValue(pushName, out Packet.Push? push))
                    throw new InvalidDataException($"{name}: expected {pushName} during login startup.");

                try
                {
                    return JObject.Parse(MessagePackSerializer.ConvertToJson(push.Content));
                }
                catch (Exception ex) when (ex is not InvalidDataException)
                {
                    throw new InvalidDataException($"{name}: expected a MessagePack map payload.", ex);
                }
            }

            static IReadOnlyList<long> RequiredIntegerArray(JObject payload, string memberName, string name)
            {
                JArray values = (JArray)RequiredToken(payload, memberName, JTokenType.Array, name);
                long[] integers = new long[values.Count];
                for (int index = 0; index < values.Count; index++)
                {
                    JToken value = values[index]!;
                    if (value.Type != JTokenType.Integer)
                        throw new InvalidDataException($"{name} {memberName}[{index}]: expected JSON Integer, got {value.Type}.");
                    integers[index] = value.Value<long>();
                }

                return integers;
            }

            static void AssertEmptyJsonArray(JObject payload, string memberName, string name)
            {
                JArray values = (JArray)RequiredToken(payload, memberName, JTokenType.Array, name);
                if (values.Count != 0)
                    throw new InvalidDataException($"{name} {memberName}: expected an empty array, got {values.Count} entries.");
            }

            static double RequiredNumericValue(JObject payload, string memberName, string name)
            {
                if (!payload.TryGetValue(memberName, out JToken? token))
                    throw new InvalidDataException($"{name}: missing JSON field '{memberName}'.");
                if (token.Type != JTokenType.Integer && token.Type != JTokenType.Float)
                    throw new InvalidDataException($"{name} {memberName}: expected JSON numeric value, got {token.Type}.");

                return token.Value<double>();
            }


            static Dictionary<long, JObject> DeserializeStartupTasksById(
                IReadOnlyList<Packet.Push> startupPushPackets,
                string name)
            {
                Dictionary<long, JObject> tasksById = new();
                int notifyTaskPushCount = 0;
                for (int pushIndex = 0; pushIndex < startupPushPackets.Count; pushIndex++)
                {
                    Packet.Push push = startupPushPackets[pushIndex];
                    if (push.Name != nameof(NotifyTask))
                        continue;

                    notifyTaskPushCount++;
                    string pushName = $"{name} NotifyTask push {notifyTaskPushCount} at startup index {pushIndex + 1}";
                    JObject notifyTaskPayload = DeserializeStartupPushContentMap(push, pushName);
                    JObject tasksPayload = RequiredObject(notifyTaskPayload, "Tasks", pushName);
                    JArray tasks = (JArray)RequiredToken(tasksPayload, "Tasks", JTokenType.Array, pushName);
                    if (tasks.Count == 0)
                        throw new InvalidDataException($"{pushName} Tasks.Tasks: expected at least one task entry.");

                    for (int taskIndex = 0; taskIndex < tasks.Count; taskIndex++)
                    {
                        if (tasks[taskIndex] is not JObject taskPayload)
                            throw new InvalidDataException($"{pushName} Tasks.Tasks[{taskIndex}]: expected JSON Object, got {tasks[taskIndex]!.Type}.");

                        long taskId = RequiredValue<long>(taskPayload, "Id", JTokenType.Integer, $"{pushName} Tasks.Tasks[{taskIndex}]");
                        tasksById.TryAdd(taskId, taskPayload);
                    }
                }

                if (notifyTaskPushCount == 0)
                    throw new InvalidDataException($"{name}: expected duplicate NotifyTask startup pushes for current event gate tasks.");

                return tasksById;
            }

            static void AssertStartupTasksContainFreshTask(
                IReadOnlyDictionary<long, JObject> tasksById,
                long expectedTaskId,
                string name)
            {
                if (!tasksById.TryGetValue(expectedTaskId, out JObject? taskPayload))
                    throw new InvalidDataException($"{name}: missing task id {expectedTaskId}.");

                AssertEqual(1L, RequiredValue<long>(taskPayload, "State", JTokenType.Integer, $"{name} task {expectedTaskId}"), $"{name} task {expectedTaskId} State");
                JArray schedule = (JArray)RequiredToken(taskPayload, "Schedule", JTokenType.Array, $"{name} task {expectedTaskId}");
                AssertEqual(1, schedule.Count, $"{name} task {expectedTaskId} Schedule count");
                if (schedule[0] is not JObject scheduleEntry)
                    throw new InvalidDataException($"{name} task {expectedTaskId} Schedule[0]: expected JSON Object, got {schedule[0]!.Type}.");
                AssertEqual(expectedTaskId, RequiredValue<long>(scheduleEntry, "Id", JTokenType.Integer, $"{name} task {expectedTaskId} Schedule[0]"), $"{name} task {expectedTaskId} Schedule[0].Id");
                AssertEqual(0L, RequiredValue<long>(scheduleEntry, "Value", JTokenType.Integer, $"{name} task {expectedTaskId} Schedule[0]"), $"{name} task {expectedTaskId} Schedule[0].Value");
            }

            static JObject DeserializeStartupPushContentMap(Packet.Push push, string name)
            {
                try
                {
                    return JObject.Parse(MessagePackSerializer.ConvertToJson(push.Content));
                }
                catch (Exception ex) when (ex is not InvalidDataException)
                {
                    throw new InvalidDataException($"{name}: expected a MessagePack map payload.", ex);
                }
            }

            static void AssertClientItemList(
                IReadOnlyList<Item>? items,
                int validItemId,
                long validItemCount,
                int invalidItemId,
                string name)
            {
                if (items is null)
                    throw new InvalidDataException($"{name}: expected initialized item list.");
                if (items.Any(item => item.Id == invalidItemId))
                    throw new InvalidDataException($"{name}: expected invalid item id {invalidItemId} to be filtered from the startup payload.");

                List<Item> validItems = items.Where(item => item.Id == validItemId).ToList();
                AssertEqual(1, validItems.Count, $"{name} valid item {validItemId} count");
                AssertEqual(validItemCount, validItems[0].Count, $"{name} valid item {validItemId} quantity");
            }

            static void AssertStartupPayloadMapContainsKeys(
                IReadOnlyDictionary<string, Packet.Push> startupPushesByName,
                string pushName,
                string name,
                params string[] requiredKeys)
            {
                if (!startupPushesByName.TryGetValue(pushName, out Packet.Push? push))
                    throw new InvalidDataException($"{name}: expected {pushName} during login startup.");

                HashSet<string> actualKeys = new(StringComparer.Ordinal);
                try
                {
                    MessagePackReader reader = new(new System.Buffers.ReadOnlySequence<byte>(push.Content));
                    int fieldCount = reader.ReadMapHeader();
                    for (int fieldIndex = 0; fieldIndex < fieldCount; fieldIndex++)
                    {
                        string key = reader.ReadString()
                            ?? throw new InvalidDataException($"{name}: expected non-nil string map key at field {fieldIndex}.");
                        actualKeys.Add(key);
                        reader.Skip();
                    }
                }
                catch (Exception ex) when (ex is not InvalidDataException)
                {
                    throw new InvalidDataException($"{name}: expected a typed MessagePack map payload.", ex);
                }

                if (actualKeys.Count == 0)
                    throw new InvalidDataException($"{name}: expected a non-empty MessagePack map payload.");

                foreach (string requiredKey in requiredKeys)
                {
                    if (!actualKeys.Contains(requiredKey))
                        throw new InvalidDataException($"{name}: expected top-level key {requiredKey}; observed {DescribePushes(actualKeys.Order().ToArray())}.");
                }
            }

            static void AssertChatBoardLoginData(
                NotifyChatBoardLoginData payload,
                long expectedCurrentChatBoardId,
                long requiredBoardId,
                string name)
            {
                AssertEqual(expectedCurrentChatBoardId, payload.CurrentChatBoardId, $"{name} CurrentChatBoardId");
                if (payload.CurrentChatBoardId <= 0)
                    throw new InvalidDataException($"{name}: expected non-zero CurrentChatBoardId.");
                if (payload.ChatBoards.Count == 0)
                    throw new InvalidDataException($"{name}: expected non-empty ChatBoards.");
                if (!payload.ChatBoards.Any(chatBoard => chatBoard.Id == payload.CurrentChatBoardId))
                    throw new InvalidDataException($"{name}: expected ChatBoards to contain current board {payload.CurrentChatBoardId}; observed {DescribePushes(payload.ChatBoards.Select(chatBoard => chatBoard.Id.ToString()).ToArray())}.");
                if (!payload.ChatBoards.Any(chatBoard => chatBoard.Id == requiredBoardId))
                    throw new InvalidDataException($"{name}: expected ChatBoards to contain board {requiredBoardId}; observed {DescribePushes(payload.ChatBoards.Select(chatBoard => chatBoard.Id.ToString()).ToArray())}.");

                for (int chatBoardIndex = 0; chatBoardIndex < payload.ChatBoards.Count; chatBoardIndex++)
                {
                    NotifyChatBoardLoginData.NotifyChatBoardLoginDataChatBoard chatBoard = payload.ChatBoards[chatBoardIndex];
                    if (chatBoard.GetTime == 0)
                        throw new InvalidDataException($"{name}: expected ChatBoards[{chatBoardIndex}] Id {chatBoard.Id} to have non-zero GetTime.");
                    if (chatBoard.EndTime < 0)
                        throw new InvalidDataException($"{name}: expected ChatBoards[{chatBoardIndex}] Id {chatBoard.Id} EndTime to be >= 0.");
                }
            }

            static void AssertForbiddenStartupPushesAbsent(
                IReadOnlyList<string> pushNames,
                IReadOnlyList<string> forbiddenPushNames,
                string name)
            {
                foreach (string forbiddenPushName in forbiddenPushNames)
                {
                    if (pushNames.Contains(forbiddenPushName))
                        throw new InvalidDataException($"{name}: expected unsupported startup push {forbiddenPushName} not to be emitted; observed {DescribePushes(pushNames)}.");
                }
            }

            static string DescribePushes(IReadOnlyList<string> pushNames)
            {
                return pushNames.Count == 0
                    ? "<none>"
                    : string.Join(" -> ", pushNames);
            }
        }

        private static void ValidateReconnectAckClientPushNoReplayStabilityCompatibility()
        {
            using MongoCollectionOverride mongoOverride = MongoCollectionOverride.InstallForShopCompatibility();

            const long playerId = 88_005;
            const string reconnectToken = "login-account-reconnect-token";
            AscNet.Common.Database.Player player = CreateDrawCompatibilityPlayer(playerId);
            player.Token = reconnectToken;
            player.PlayerData.LastLoginTime = DateTimeOffset.UtcNow.AddDays(-2).ToUnixTimeSeconds();
            player.PlayerData.NewPlayerTaskActiveDay = 9;
            player.GatherRewards = [6, 7];
            AscNet.Common.Database.Character character = CreateDrawCompatibilityCharacter(playerId);
            character.Characters.Add(CreateLoginAccountCompatibilityCharacter(1021001, fashionId: 3021001));
            AscNet.Common.Database.Inventory inventory = CreateDrawCompatibilityInventory(
                playerId,
                [new Item { Id = AscNet.Common.Database.Inventory.Coin, Count = 12_345 }]);

            using LoopbackSessionHarness harness = new(
                character,
                player,
                inventory,
                "login-account-reconnect-ack-compat-test");
            harness.Session.stage = CreateLoginAccountCompatibilityStage(playerId);

            long lastLoginTimeBeforeReconnectAck = player.PlayerData.LastLoginTime;
            int newPlayerTaskActiveDayBeforeReconnectAck = player.PlayerData.NewPlayerTaskActiveDay;
            int[] gatherRewardsBeforeReconnectAck = player.GatherRewards.ToArray();

            const int reconnectLastMsgSeqNo = 123;
            const int reconnectPacketId = 13_008;
            InvokeRegisteredRequestHandler(
                nameof(ReconnectRequest),
                harness.Session,
                reconnectPacketId,
                new ReconnectRequest
                {
                    Token = reconnectToken,
                    PlayerId = (uint)playerId,
                    LastMsgSeqNo = reconnectLastMsgSeqNo
                });
            Packet reconnectPacket = harness.ReadPacket("ReconnectRequest valid token response");
            AssertEqual(Packet.ContentType.Response, reconnectPacket.Type, "ReconnectRequest valid token response packet type");
            Packet.Response reconnectPacketResponse = MessagePackSerializer.Deserialize<Packet.Response>(reconnectPacket.Content);
            AssertEqual(reconnectPacketId, reconnectPacketResponse.Id, "ReconnectRequest valid token response packet id");
            AssertEqual(nameof(ReconnectResponse), reconnectPacketResponse.Name, "ReconnectRequest valid token response packet name");

            MessagePackReader reconnectPayloadReader = new(new System.Buffers.ReadOnlySequence<byte>(reconnectPacketResponse.Content));
            int reconnectFieldCount = reconnectPayloadReader.ReadMapHeader();
            bool sawOfflineMessages = false;
            for (int fieldIndex = 0; fieldIndex < reconnectFieldCount; fieldIndex++)
            {
                string key = reconnectPayloadReader.ReadString()
                    ?? throw new InvalidDataException($"ReconnectResponse: expected non-nil string map key at field {fieldIndex}.");
                if (key == nameof(ReconnectResponse.OfflineMessages))
                {
                    sawOfflineMessages = true;
                    if (reconnectPayloadReader.NextMessagePackType != MessagePackType.Nil)
                        throw new InvalidDataException($"ReconnectResponse OfflineMessages: expected MessagePack nil, got {reconnectPayloadReader.NextMessagePackType}.");
                    reconnectPayloadReader.ReadNil();
                }
                else
                {
                    reconnectPayloadReader.Skip();
                }
            }
            if (!sawOfflineMessages)
                throw new InvalidDataException("ReconnectResponse: expected OfflineMessages field.");

            ReconnectResponse reconnectResponse = MessagePackSerializer.Deserialize<ReconnectResponse>(reconnectPacketResponse.Content);
            AssertEqual(0, reconnectResponse.Code, "ReconnectResponse valid token Code");
            AssertEqual(reconnectToken, reconnectResponse.ReconnectToken, "ReconnectResponse valid token ReconnectToken");

            harness.SendClientPush("ReconnectAck", []);

            if (harness.TryReadAvailablePacket("ReconnectAck client push follow-up packet", out Packet followUpPacket)
                && followUpPacket.Type == Packet.ContentType.Push)
            {
                Packet.Push followUpPush = MessagePackSerializer.Deserialize<Packet.Push>(followUpPacket.Content);
                string[] forbiddenStartupReplayPushes =
                [
                    nameof(NotifyLogin),
                    nameof(NotifyPayInfo),
                    "NotifyPassportBaseInfo",
                    nameof(NotifyItemDataList),
                    nameof(NotifyStageData),
                    nameof(NotifyCharacterDataList)
                ];

                if (forbiddenStartupReplayPushes.Contains(followUpPush.Name))
                    throw new InvalidDataException($"ReconnectAck client push follow-up packet: expected no startup replay push, observed {followUpPush.Name}.");
            }

            AssertEqual(lastLoginTimeBeforeReconnectAck, player.PlayerData.LastLoginTime, "ReconnectAck client push PlayerData.LastLoginTime stability");
            AssertEqual(newPlayerTaskActiveDayBeforeReconnectAck, player.PlayerData.NewPlayerTaskActiveDay, "ReconnectAck client push PlayerData.NewPlayerTaskActiveDay stability");
            AssertIntegerList(
                gatherRewardsBeforeReconnectAck.Select(rewardId => (long)rewardId).ToArray(),
                player.GatherRewards.Select(rewardId => (long)rewardId).ToArray(),
                "ReconnectAck client push gather rewards stability");
        }

        private static void ValidateClientVersionRequestCompatibility()
        {
            ValidateRegionalConfigTab();
            JObject versions = JsonSnapshot.LoadObject("Configs/version_config.json");
            JProperty current = versions.Properties().MaxBy(entry => Version.Parse(entry.Name))!;
            string enDocumentVersion = current.Value.Value<string>("DocumentVersion")!;
            // The server echoes the client's own handshake version; all 4.8.0 regions share one today, so use any
            // configured document version (current packages or older tuples) that differs from the EN default.
            string krDocumentVersion = versions.Properties()
                .SelectMany(entry => new[] { (JObject)entry.Value }
                    .Concat(((JObject?)entry.Value["Packages"])?.Properties().Select(package => (JObject)package.Value) ?? []))
                .Select(entry => entry.Value<string>("DocumentVersion")!)
                .FirstOrDefault(version => version != enDocumentVersion)
                ?? throw new InvalidDataException("Regional regression needs a document version that differs from EN.");

            // Three sessions on one process: EN and KR clients that handshake, plus a legacy session that never does.
            long nextPlayerId = 88_006;
            LoopbackSessionHarness NewHarness(string name)
            {
                long playerId = nextPlayerId++;
                return new(
                    CreateDrawCompatibilityCharacter(playerId),
                    CreateDrawCompatibilityPlayer(playerId),
                    CreateDrawCompatibilityInventory(playerId, []),
                    name);
            }

            using LoopbackSessionHarness en = NewHarness("login-account-client-version-en");
            using LoopbackSessionHarness kr = NewHarness("login-account-client-version-kr");
            using LoopbackSessionHarness legacy = NewHarness("login-account-client-version-legacy");

            int packetId = 13_000;
            void Handshake(LoopbackSessionHarness harness, string documentVersion)
            {
                int id = ++packetId;
                InvokeRegisteredRequestHandler(nameof(HandshakeRequest), harness.Session, id,
                    new HandshakeRequest { DocumentVersion = documentVersion, Sha1 = "", ApplicationVersion = "4.8.0" });
                ReadResponsePayload<HandshakeResponse>(harness, id, nameof(HandshakeResponse), "HandshakeRequest response");
            }

            ClientVersionResponse RequestVersion(LoopbackSessionHarness harness)
            {
                int id = ++packetId;
                InvokeRegisteredRequestHandler(nameof(ClientVersionRequest), harness.Session, id, new ClientVersionRequest { Version = "4.5.0" });
                return ReadResponsePayload<ClientVersionResponse>(harness, id, nameof(ClientVersionResponse), "ClientVersionRequest response");
            }

            string NotifiedVersion(LoopbackSessionHarness harness)
            {
                RequiredMethod(RequiredAscNetGameServerType("AscNet.GameServer.Handlers.AccountModule"), "SendEmptyStartupPush",
                    BindingFlags.Static | BindingFlags.NonPublic, [typeof(AscNet.GameServer.Session), typeof(string)])
                    .Invoke(null, [harness.Session, "NotifyClientVersion"]);
                Packet.Push push = TowerReadPush(harness, "NotifyClientVersion");
                JObject payload = JObject.Parse(MessagePackSerializer.ConvertToJson(push.Content));
                AssertEqual(false, payload.Value<bool>("KickOut"), "NotifyClientVersion does not eject older clients");
                return payload.Value<string>("Version")!;
            }

            Handshake(en, enDocumentVersion);
            Handshake(kr, krDocumentVersion);

            // Interleave so a process-wide cached value would leak between regions.
            ClientVersionResponse krResponse = RequestVersion(kr);
            ClientVersionResponse enResponse = RequestVersion(en);
            ClientVersionResponse legacyResponse = RequestVersion(legacy);
            AssertEqual(0, krResponse.Code, "ClientVersionResponse Code");
            AssertEqual(krDocumentVersion, krResponse.Version, "KR session ClientVersionResponse uses its handshake document version");
            AssertEqual(enDocumentVersion, enResponse.Version, "EN session ClientVersionResponse uses its handshake document version");
            AssertEqual(enDocumentVersion, legacyResponse.Version, "session without handshake falls back to the shared EN document version");
            AssertEqual(krDocumentVersion, NotifiedVersion(kr), "KR session NotifyClientVersion document version");
            AssertEqual(enDocumentVersion, NotifiedVersion(en), "EN session NotifyClientVersion document version");
            AssertEqual(enDocumentVersion, NotifiedVersion(legacy), "legacy session NotifyClientVersion document version");
            if (krResponse.Version == current.Name)
                throw new InvalidDataException("ClientVersionResponse must return the document version, not the application version.");
            AssertEqual(false, krResponse.KickOut, "older-client request does not force restart");
        }

        private static void ValidateLoginAccountNoticeFixtures()
        {
            AssertNoticeFixtureHasNonEmptyContent("SecondMenuNotice.json", "SecondMenuNotice");
            AssertNoticeFixtureHasEmptyContent("PopUpPicNotice.json", "PopUpPicNotice");

            static void AssertNoticeFixtureHasNonEmptyContent(string fileName, string name)
            {
                JArray content = RequiredNoticeContent(fileName, name);
                if (content.Count == 0)
                    throw new InvalidDataException($"{name} Content: expected at least one notice entry.");
            }

            static void AssertNoticeFixtureHasEmptyContent(string fileName, string name)
            {
                JArray content = RequiredNoticeContent(fileName, name);
                if (content.Count != 0)
                    throw new InvalidDataException($"{name} Content: expected an initialized empty array, got {content.Count} notice entries.");
            }

            static JArray RequiredNoticeContent(string fileName, string name)
            {
                string path = ResourcePath("Configs", "Notices", "4.5.0", fileName);
                JObject notice = JObject.Parse(File.ReadAllText(path));
                return notice.Value<JArray>("Content")
                    ?? throw new InvalidDataException($"{name} Content: expected a JSON array.");
            }
        }

        private static void ValidateSyncReadGameNoticeRequestCompatibility()
        {
            const string requestName = "SyncReadGameNoticeRequest";
            const string responseName = "SyncReadGameNoticeResponse";

            MethodInfo handlerMethod = GetRegisteredRequestHandlerMethod(requestName);
            AssertEqual("SyncReadGameNoticeRequestHandler", handlerMethod.Name, $"{requestName} registered handler method");

            RequestPacketHandlerDelegate handler = GetRegisteredRequestHandler(requestName);
            const long playerId = 88_007;
            using LoopbackSessionHarness harness = new(
                CreateDrawCompatibilityCharacter(playerId),
                CreateDrawCompatibilityPlayer(playerId),
                CreateDrawCompatibilityInventory(playerId, []),
                "login-account-sync-read-game-notice-compat-test");
            harness.Session.stage.Id = ObjectId.GenerateNewId();
            AscNet.Common.Database.Stage.collection.InsertOne(harness.Session.stage);
            if (AscNet.Common.Database.Stage.collection.CountDocuments(
                    Builders<AscNet.Common.Database.Stage>.Filter.Eq(stage => stage.Id, harness.Session.stage.Id)) != 1)
                throw new InvalidDataException("Game notice login fixture Stage was not inserted into its active collection.");

            const string noticeId = "6a1e0fd0f1b4a13fd8bf4900";
            const long modifyTime = 1_780_355_024;
            const long endTime = 1_783_580_100;
            SyncReadGameNoticeRequest request = new()
            {
                GameNoticeInfos =
                [
                    new RedPointGameNoticeInfo
                    {
                        NoticeId = noticeId,
                        ModifyTime = modifyTime,
                        EndTime = endTime
                    }
                ]
            };
            SyncReadGameNoticeRequest requestRoundTrip = MessagePackSerializer.Deserialize<SyncReadGameNoticeRequest>(
                MessagePackSerializer.Serialize(request));
            AssertEqual(1, requestRoundTrip.GameNoticeInfos.Count, $"{requestName} GameNoticeInfos MessagePack round-trip count");
            RedPointGameNoticeInfo noticeInfoRoundTrip = requestRoundTrip.GameNoticeInfos[0];
            AssertEqual(noticeId, noticeInfoRoundTrip.NoticeId, $"{requestName} GameNoticeInfos[0].NoticeId MessagePack round-trip");
            AssertEqual(modifyTime, noticeInfoRoundTrip.ModifyTime, $"{requestName} GameNoticeInfos[0].ModifyTime MessagePack round-trip");
            AssertEqual(endTime, noticeInfoRoundTrip.EndTime, $"{requestName} GameNoticeInfos[0].EndTime MessagePack round-trip");

            const int packetId = 13_010;
            Packet.Request packet = new()
            {
                Id = packetId,
                Name = requestName,
                Content = MessagePackSerializer.Serialize(requestRoundTrip)
            };

            try
            {
                handler.Invoke(harness.Session, packet);
            }
            catch (Exception exception)
            {
                throw new InvalidDataException($"{requestName}: registered handler invocation failed for verified live MessagePack payload shape.", exception);
            }

            Type responseType = RequiredAscNetGameServerType($"AscNet.GameServer.Handlers.{responseName}");
            object response = ReadResponsePayload(
                harness,
                packetId,
                responseName,
                $"{requestName} response",
                responseType);
            AssertEqual(0, GetRequiredIntegerMember(response, "Code"), $"{responseName} Code");

            AssertSingleGameNoticeInfo(
                harness.Session.player.RedPointRecords?.GameNoticeInfos,
                noticeId,
                modifyTime,
                endTime,
                $"{requestName} persisted Player.RedPointRecords.GameNoticeInfos");

            Type accountModule = RequiredAscNetGameServerType("AscNet.GameServer.Handlers.AccountModule");
            MethodInfo buildNotifyLogin = RequiredMethod(
                accountModule,
                "BuildNotifyLogin",
                BindingFlags.Static | BindingFlags.NonPublic,
                [typeof(Session)]);
            harness.Session.stage = AscNet.Common.Database.Stage.Reload(harness.Session.stage.Id, playerId);
            NotifyLogin notifyLogin = buildNotifyLogin.Invoke(null, [harness.Session]) as NotifyLogin
                ?? throw new InvalidDataException("AccountModule.BuildNotifyLogin returned nil or a non-NotifyLogin payload.");
            NotifyLogin notifyLoginRoundTrip = MessagePackSerializer.Deserialize<NotifyLogin>(
                MessagePackSerializer.Serialize(notifyLogin));
            AssertSingleGameNoticeInfo(
                notifyLoginRoundTrip.RedPointRecords?.GameNoticeInfos,
                noticeId,
                modifyTime,
                endTime,
                $"{requestName} NotifyLogin RedPointRecords.GameNoticeInfos MessagePack round-trip");

            static void AssertSingleGameNoticeInfo(
                IReadOnlyList<RedPointGameNoticeInfo>? actual,
                string expectedNoticeId,
                long expectedModifyTime,
                long expectedEndTime,
                string name)
            {
                if (actual is null)
                    throw new InvalidDataException($"{name}: expected persisted live notice info, got nil.");
                AssertEqual(1, actual.Count, $"{name} count");
                RedPointGameNoticeInfo actualNoticeInfo = actual[0];
                AssertEqual(expectedNoticeId, actualNoticeInfo.NoticeId, $"{name}[0].NoticeId");
                AssertEqual(expectedModifyTime, actualNoticeInfo.ModifyTime, $"{name}[0].ModifyTime");
                AssertEqual(expectedEndTime, actualNoticeInfo.EndTime, $"{name}[0].EndTime");
            }
        }

        private static void ValidateLifeTreeFinishProcessRequestCompatibility()
        {
            using MongoCollectionOverride noOpStages = MongoCollectionOverride.InstallNoOpStageCollection(); // login persists Stage rollover
            using MongoCollectionOverride mongoOverride =
                MongoCollectionOverride.InstallForMainLine2MessageStateCompatibility(
                    out RecordingMongoCollectionProxy<AscNet.Common.Database.Player> playerCollection);
            const string requestName = nameof(LifeTreeFinishProcess…62152 tokens truncated…                    Packet.Response response = MessagePackSerializer.Deserialize<Packet.Response>(packet.Content);
                        AssertEqual(expectedPacketId, response.Id, "FightSettleResponse unknown Stage.tsv row packet id");
                        AssertEqual(nameof(FightSettleResponse), response.Name, "FightSettleResponse unknown Stage.tsv row packet name");
                        settleResponse = MessagePackSerializer.Deserialize<FightSettleResponse>(response.Content);
                        break;
                    default:
                        throw new InvalidDataException($"FightSettleRequest unknown Stage.tsv row: unexpected packet type {packet.Type}.");
                }
            }

            if (stagePush is null)
                throw new InvalidDataException("FightSettleRequest unknown Stage.tsv row: expected NotifyStageData push.");
            if (settleResponse is null)
                throw new InvalidDataException("FightSettleRequest unknown Stage.tsv row: expected FightSettleResponse.");

            return (stagePush, settleResponse);
        }

        private static FightSettleResponse ReadFightSettleResponseAndAssertNoForbiddenPushes(
            LoopbackSessionHarness harness,
            int expectedPacketId,
            string name)
        {
            FightSettleResponse? settleResponse = null;

            for (int packetIndex = 0; packetIndex < 16 && settleResponse is null; packetIndex++)
            {
                Packet packet = harness.ReadPacket(packetIndex == 0
                    ? $"{name} first packet"
                    : $"{name} packet {packetIndex + 1}");

                switch (packet.Type)
                {
                    case Packet.ContentType.Push:
                        Packet.Push push = MessagePackSerializer.Deserialize<Packet.Push>(packet.Content);
                        AssertFightSettleRetreatDidNotEmitForbiddenPush(push.Name, name);
                        break;
                    case Packet.ContentType.Response:
                        Packet.Response response = MessagePackSerializer.Deserialize<Packet.Response>(packet.Content);
                        AssertEqual(expectedPacketId, response.Id, $"{name} packet id");
                        AssertEqual(nameof(FightSettleResponse), response.Name, $"{name} packet name");
                        settleResponse = MessagePackSerializer.Deserialize<FightSettleResponse>(response.Content);
                        break;
                    default:
                        throw new InvalidDataException($"{name}: unexpected packet type {packet.Type}.");
                }
            }

            if (settleResponse is null)
                throw new InvalidDataException($"{name}: expected FightSettleResponse.");

            int followUpPacketIndex = 0;
            while (harness.TryReadAvailablePacket($"{name} follow-up packet {followUpPacketIndex + 1}", out Packet followUpPacket))
            {
                followUpPacketIndex++;
                if (followUpPacket.Type == Packet.ContentType.Push)
                {
                    Packet.Push followUpPush = MessagePackSerializer.Deserialize<Packet.Push>(followUpPacket.Content);
                    AssertFightSettleRetreatDidNotEmitForbiddenPush(followUpPush.Name, name);
                    continue;
                }

                throw new InvalidDataException($"{name}: unexpected follow-up packet type {followUpPacket.Type} after FightSettleResponse.");
            }

            return settleResponse;
        }

        private static void AssertFightSettleRetreatDidNotEmitForbiddenPush(string pushName, string name)
        {
            string[] forbiddenPushNames =
            [
                nameof(NotifyStageData),
                nameof(NotifyItemDataList),
                nameof(NotifyEquipDataList),
                nameof(NotifyCharacterDataList),
                nameof(FashionSyncNotify),
                nameof(NotifyTask),
                nameof(NotifyTaskData)
            ];

            if (forbiddenPushNames.Contains(pushName, StringComparer.Ordinal))
                throw new InvalidDataException($"{name}: failed/retreat settle must not emit {pushName}.");
        }

        private static void AssertRetailRetreatFightSettleResponse(FightSettleResponse settleResponse, uint expectedStageId, int expectedLeftTime)
        {
            AssertEqual(0, settleResponse.Code, "FightSettleResponse retail retreat Code");
            if (settleResponse.Settle is null)
                throw new InvalidDataException("FightSettleResponse retail retreat: expected Settle payload.");
            AssertEqual(false, settleResponse.Settle.IsWin, "FightSettleResponse retail retreat Settle.IsWin");
            AssertEqual(expectedStageId, (uint)settleResponse.Settle.StageId, "FightSettleResponse retail retreat Settle.StageId");
            AssertEqual(0, settleResponse.Settle.StarsMark, "FightSettleResponse retail retreat Settle.StarsMark");
            AssertEqual(0, settleResponse.Settle.Achievement, "FightSettleResponse retail retreat Settle.Achievement");
            if (settleResponse.Settle.RewardGoodsList is not null)
                throw new InvalidDataException($"FightSettleResponse retail retreat Settle.RewardGoodsList: expected nil, got {settleResponse.Settle.RewardGoodsList.Count} rewards.");
            if (settleResponse.Settle.MultiRewardGoodsList is not null)
                throw new InvalidDataException($"FightSettleResponse retail retreat Settle.MultiRewardGoodsList: expected nil, got {settleResponse.Settle.MultiRewardGoodsList.Count} reward groups.");
            AssertEqual(0, settleResponse.Settle.ChallengeCount, "FightSettleResponse retail retreat Settle.ChallengeCount");
            AssertEqual(expectedLeftTime, settleResponse.Settle.LeftTime, "FightSettleResponse retail retreat Settle.LeftTime");
        }

        private static void AssertPassedUnknownStageDatum(StageDatum stageDatum, string name)
        {
            AssertEqual(true, stageDatum.Passed, $"{name} Passed");
            AssertEqual(7L, stageDatum.StarsMark, $"{name} StarsMark");
            AssertEqual(1L, stageDatum.PassTimesTotal, $"{name} PassTimesTotal");
        }

        private static List<RewardGoodsTable> ResolveRewardGoods(int rewardId, IReadOnlyCollection<RewardGoodsTable> rewardGoodsTables, string name)
        {
            RewardTable rewardTable = TableReaderV2.Parse<RewardTable>().FirstOrDefault(reward => reward.Id == rewardId)
                ?? throw new InvalidDataException($"{name}: missing RewardTable id {rewardId}.");
            if (rewardTable.SubIds.Count == 0)
                throw new InvalidDataException($"{name}: RewardTable {rewardId} has no SubIds.");

            HashSet<int> rewardSubIds = rewardTable.SubIds.ToHashSet();
            List<RewardGoodsTable> rewardGoods = rewardGoodsTables
                .Where(goods => rewardSubIds.Contains(goods.Id))
                .ToList();
            int[] missingRewardGoodsIds = rewardSubIds.Except(rewardGoods.Select(goods => goods.Id)).ToArray();
            if (missingRewardGoodsIds.Length > 0)
                throw new InvalidDataException($"{name}: missing RewardGoods rows for SubIds {string.Join(", ", missingRewardGoodsIds)}.");

            return rewardGoods;
        }

        private static void ValidateStoryTaskProgressCompatibility(int passedStageId, int expectedStoryTaskId)
        {
            const int taskStateAchieved = 3;
            const int taskStateFinish = 4;

            StoryTaskConditionTable storyTaskCondition = TableReaderV2.Parse<StoryTaskConditionTable>()
                .Single(condition => condition.Params.Contains(passedStageId));
            AssertEqual(expectedStoryTaskId, storyTaskCondition.Id, $"StoryTaskCondition stage {passedStageId} Id");

            StoryTaskTable storyTask = TableReaderV2.Parse<StoryTaskTable>()
                .Single(task => task.Condition == storyTaskCondition.Id);
            AssertEqual(expectedStoryTaskId, storyTask.Id, $"StoryTask stage {passedStageId} task id");
            AssertEqual(1, storyTask.Result, $"StoryTask {expectedStoryTaskId} required progress");

            Session session = CreateStoryTaskProgressSession(passedStageId);
            LoginTask achievedTask = RequiredStoryLoginTask(BuildStoryTaskData(session), expectedStoryTaskId);
            AssertEqual(taskStateAchieved, achievedTask.State, $"BuildStoryTaskData task {expectedStoryTaskId} achieved state");
            AssertEqual(1, achievedTask.Schedule.Count, $"BuildStoryTaskData task {expectedStoryTaskId} schedule count");
            AssertEqual((uint)storyTaskCondition.Id, achievedTask.Schedule[0].Id, $"BuildStoryTaskData task {expectedStoryTaskId} condition id");
            AssertEqual(storyTask.Result, achievedTask.Schedule[0].Value, $"BuildStoryTaskData task {expectedStoryTaskId} progress value");

            if (!session.stage.AddFinishedTask(expectedStoryTaskId))
                throw new InvalidDataException($"Stage failed to mark story task {expectedStoryTaskId} finished.");

            LoginTask finishedTask = RequiredStoryLoginTask(BuildStoryTaskData(session), expectedStoryTaskId);
            AssertEqual(taskStateFinish, finishedTask.State, $"BuildStoryTaskData task {expectedStoryTaskId} finished state");
            AssertEqual(storyTask.Result, finishedTask.Schedule[0].Value, $"BuildStoryTaskData task {expectedStoryTaskId} finished progress value");
        }

        private static void ValidateGeneralMissionProgressCompatibility()
        {
            const int taskStateActive = 1;
            const int taskStateAchieved = 3;
            const int taskStateFinish = 4;
            long day = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 86_400;
            Session session = (Session)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Session));
            AscNet.Common.Database.Player taskPlayer = new()
            {
                PlayerData = new PlayerData
                {
                    Level = 60,
                    NewPlayerTaskActiveDay = 7
                },
                MissionProgress = new AscNet.Common.Database.MissionProgressState
                {
                    DailyResetDay = day,
                    WeeklyResetWeek = (day + 3) / 7,
                    ConditionCounters = new()
                    {
                        [2004] = 1
                    }
                }
            };
            CurrentConditionTable characterLevelCondition = TableReaderV2.Parse<CurrentConditionTable>()
                .Single(condition => condition.Id == 3300);
            AscNet.Common.Database.Character taskCharacter = new()
            {
                Characters = [new CharacterData
                {
                    Id = checked((uint)characterLevelCondition.Params[0]),
                    Quality = characterLevelCondition.Params[1],
                    Level = characterLevelCondition.Params[2],
                    Grade = characterLevelCondition.Params[3]
                }],
                Equips = Enumerable.Range(1, 24)
                    .Select(id => new EquipData
                    {
                        Id = (uint)id,
                        TemplateId = 3066001,
                        Level = 1,
                        Breakthrough = 0
                    })
                    .ToList(),
                Fashions = new()
            };
            AscNet.Common.Database.Inventory taskInventory = new()
            {
                Uid = -1,
                Items = [new Item { Id = AscNet.Common.Database.Inventory.Coin, Count = 1_000_000 }]
            };
            AscNet.Common.Database.Stage taskStage = new()
            {
                Uid = -1,
                Stages = new(),
                Course = new(),
                FinishedTasks = new()
            };
            session.Authenticate(taskPlayer, taskCharacter, taskStage, taskInventory);
            var chapterRows = TableReaderV2.Parse<AscNet.Table.V2.share.fuben.mainline.ChapterTable>()
                .ToDictionary(row => row.ChapterId);
            foreach (uint stageId in TableReaderV2.Parse<AscNet.Table.V2.share.fuben.mainline.ChapterMainTable>()
                .Select(row => row.ChapterId.FirstOrDefault())
                .Where(id => chapterRows.TryGetValue(id, out var chapter) && chapter.StageId.Count > 0)
                .Distinct().Take(7).SelectMany(id => chapterRows[id].StageId)
                .Where(id => id > 0).Distinct().Select(id => checked((uint)id)))
            {
                session.stage.AddStage(new StageDatum
                {
                    StageId = stageId,
                    Passed = true,
                    StarsMark = 7,
                    PassTimesTotal = 1
                });
            }

            List<LoginTask> tasks = BuildTaskData(session);
            LoginTask chapterTask = RequiredStoryLoginTask(tasks, 8028);
            AssertEqual(taskStateAchieved, chapterTask.State, "Beginner chapter mission achieved state");
            AssertEqual(7, chapterTask.Schedule[0].Value, "Beginner chapter mission progress");
            LoginTask levelTask = RequiredStoryLoginTask(tasks, 8029);
            AssertEqual(taskStateAchieved, levelTask.State, "Beginner level mission achieved state");
            AssertEqual(60, levelTask.Schedule[0].Value, "Beginner level mission progress");
            LoginTask loginTask = RequiredStoryLoginTask(tasks, 8030);
            AssertEqual(taskStateAchieved, loginTask.State, "Beginner login mission achieved state");
            AssertEqual(2, loginTask.Schedule[0].Value, "Beginner login mission progress");
            LoginTask noviceChapterTask = RequiredStoryLoginTask(tasks, 7861);
            AssertEqual(taskStateAchieved, noviceChapterTask.State, "Novice chapter mission achieved state");
            AssertEqual(7, noviceChapterTask.Schedule[0].Value, "Novice chapter mission progress");
            LoginTask noviceLoginTask = RequiredStoryLoginTask(tasks, 7862);
            AssertEqual(taskStateAchieved, noviceLoginTask.State, "Novice login mission achieved state");
            AssertEqual(7, noviceLoginTask.Schedule[0].Value, "Novice login mission progress");
            LoginTask noviceLevelTask = RequiredStoryLoginTask(tasks, 7863);
            AssertEqual(taskStateAchieved, noviceLevelTask.State, "Novice level mission achieved state");
            AssertEqual(55, noviceLevelTask.Schedule[0].Value, "Novice level mission progress");
            AssertEqual(taskStateAchieved, RequiredStoryLoginTask(tasks, 3001699).State, "Daily login mission achieved state");
            AssertEqual(taskStateAchieved, RequiredStoryLoginTask(tasks, 3001701).State, "Daily stage mission achieved state");
            LoginTask achievementLevelTask = RequiredStoryLoginTask(tasks, 3660);
            AssertEqual(taskStateAchieved, achievementLevelTask.State, "Achievement commandant level state");
            AssertEqual(10, achievementLevelTask.Schedule[0].Value, "Achievement commandant level progress");
            LoginTask achievementCharacterTask = RequiredStoryLoginTask(tasks, 3300);
            AssertEqual(taskStateAchieved, achievementCharacterTask.State, "Achievement character level state");
            AssertEqual(1, achievementCharacterTask.Schedule[0].Value, "Achievement character level progress");
            LoginTask phantomPainCageTask = RequiredStoryLoginTask(tasks, 3040);
            AssertEqual(taskStateActive, phantomPainCageTask.State, "Unplayed Phantom Pain Cage achievement state");
            AssertEqual(0, phantomPainCageTask.Schedule[0].Value, "Unplayed Phantom Pain Cage achievement progress");
            LoginTask warZoneTask = RequiredStoryLoginTask(tasks, 3050);
            AssertEqual(taskStateActive, warZoneTask.State, "Unplayed War Zone achievement state");
            AssertEqual(0, warZoneTask.Schedule[0].Value, "Unplayed War Zone achievement progress");
            LoginTask leveledMemoryTask = RequiredStoryLoginTask(tasks, 7865);
            AssertEqual(taskStateActive, leveledMemoryTask.State, "Unleveled Memory mission state");
            AssertEqual(0, leveledMemoryTask.Schedule[0].Value, "Unleveled Memory mission progress");
            LoginTask overclockedEquipmentTask = RequiredStoryLoginTask(tasks, 7807);
            AssertEqual(taskStateActive, overclockedEquipmentTask.State, "Non-overclocked equipment mission state");
            AssertEqual(0, overclockedEquipmentTask.Schedule[0].Value, "Non-overclocked equipment mission progress");
            HashSet<int> loginTaskIds = tasks.Select(task => (int)task.Id).ToHashSet();
            int[] missingNoviceTaskIds = TableReaderV2.Parse<CurrentTaskTable>()
                .Where(task => task.Type is 7 or 71 or 91)
                .Select(task => task.Id)
                .Where(taskId => !loginTaskIds.Contains(taskId))
                .ToArray();
            if (missingNoviceTaskIds.Length > 0)
                throw new InvalidDataException($"Login task payload omitted Novice task IDs: {string.Join(", ", missingNoviceTaskIds)}.");
            int[] missingAchievementTaskIds = TableReaderV2.Parse<CurrentTaskTable>()
                .Where(task => task.Type is 4 or 6)
                .Select(task => task.Id)
                .Where(taskId => !loginTaskIds.Contains(taskId))
                .ToArray();
            if (missingAchievementTaskIds.Length > 0)
                throw new InvalidDataException($"Login task payload omitted Achievement task IDs: {string.Join(", ", missingAchievementTaskIds)}.");

            session.player.MissionProgress.ClaimedTaskIds.Add(3001701);
            LoginTask claimedTask = RequiredStoryLoginTask(BuildTaskData(session), 3001701);
            AssertEqual(taskStateFinish, claimedTask.State, "Claimed daily mission finished state");

            CurrentTaskTable currentTask = TableReaderV2.Parse<CurrentTaskTable>().Single(task => task.Id == 8028);
            CurrentConditionTable currentCondition = TableReaderV2.Parse<CurrentConditionTable>().Single(condition => condition.Id == currentTask.Condition);
            AssertEqual(15226, currentCondition.Type, "Beginner chapter mission condition type");
            if (!TableReaderV2.Parse<CurrentRewardTable>().Any(reward => reward.Id == currentTask.RewardId))
                throw new InvalidDataException($"Current reward {currentTask.RewardId} for task {currentTask.Id} is missing.");
            CurrentRewardTable currentReward = TableReaderV2.Parse<CurrentRewardTable>().Single(reward => reward.Id == currentTask.RewardId);
            HashSet<int> currentRewardGoodsIds = TableReaderV2.Parse<CurrentRewardGoodsTable>().Select(goods => goods.Id).ToHashSet();
            if (currentReward.SubIds.Count == 0 || currentReward.SubIds.Any(id => !currentRewardGoodsIds.Contains(id)))
                throw new InvalidDataException($"Current reward {currentReward.Id} does not resolve every reward-good row.");
        }

        private static List<LoginTask> BuildTaskData(Session session)
        {
            Type taskModule = RequiredAscNetGameServerType("AscNet.GameServer.Handlers.TaskModule");
            MethodInfo buildTaskData = RequiredMethod(
                taskModule,
                "BuildTaskData",
                BindingFlags.Static | BindingFlags.Public,
                [typeof(Session)]);
            return (List<LoginTask>?)buildTaskData.Invoke(null, [session])
                ?? throw new InvalidDataException("TaskModule.BuildTaskData returned nil.");
        }

        private static Session CreateStoryTaskProgressSession(int passedStageId)
        {
            Session session = (Session)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Session));
            AscNet.Common.Database.Stage storyStage = new()
            {
                Uid = -1,
                Stages = new(),
                Course = new(),
                FinishedTasks = new()
            };
            storyStage.AddStage(new StageDatum
            {
                StageId = passedStageId,
                StarsMark = 7,
                Passed = true,
                PassTimesToday = 0,
                PassTimesTotal = 1
            });
            session.Authenticate(
                CreateDrawCompatibilityPlayer(-1),
                CreateDrawCompatibilityCharacter(-1),
                storyStage,
                CreateDrawCompatibilityInventory(-1, []));
            return session;
        }

        private static List<LoginTask> BuildStoryTaskData(Session session)
        {
            Type taskModule = RequiredAscNetGameServerType("AscNet.GameServer.Handlers.TaskModule");
            MethodInfo buildStoryTaskData = RequiredMethod(
                taskModule,
                "BuildStoryTaskData",
                BindingFlags.Static | BindingFlags.Public,
                [typeof(Session)]);

            return (List<LoginTask>?)buildStoryTaskData.Invoke(null, [session])
                ?? throw new InvalidDataException("TaskModule.BuildStoryTaskData returned nil.");
        }

        private static LoginTask RequiredStoryLoginTask(IEnumerable<LoginTask> tasks, int taskId)
        {
            return tasks.SingleOrDefault(task => task.Id == (uint)taskId)
                ?? throw new InvalidDataException($"BuildStoryTaskData did not include story task {taskId}.");
        }

        private sealed record PersistenceHandlerContract(string RequestName, string HandlerMethodName);

        private static void ValidateSimulatedBattlefieldCompatibility()
        {
            using MongoCollectionOverride mongoOverride = MongoCollectionOverride.InstallForShopCompatibility();
            const long capturedBaseTime = 1_783_918_800;
            const long playerId = 99_401;
            AscNet.Common.Database.Player player = CreateDrawCompatibilityPlayer(playerId);
            player.PlayerData.Name = "Battlefield Tester";
            player.SimulatedBattlefield = new();

            List<ArenaLevelTable> arenaLevels = TableReaderV2.Parse<ArenaLevelTable>();
            List<ChallengeAreaTable> challenges = TableReaderV2.Parse<ChallengeAreaTable>();
            Dictionary<int, AreaStageTable> areaStages = TableReaderV2.Parse<AreaStageTable>().ToDictionary(row => row.Id);
            Dictionary<int, ArenaGroupFightEventTable> arenaGroupFightEvents = TableReaderV2.Parse<ArenaGroupFightEventTable>().ToDictionary(row => row.Id);
            Dictionary<int, MarkTable> marks = TableReaderV2.Parse<MarkTable>().ToDictionary(row => row.MarkId);
            JObject battlefieldConfig = JObject.Parse(File.ReadAllText(ResourcePath("Configs", "simulated_battlefield.json")));
            int heroArenaLevel = battlefieldConfig["ArenaActivity"]?.Value<int>("HeroArenaLevel") ?? 0;
            int maxArenaMerit = battlefieldConfig["ArenaActivity"]?.Value<int>("MaxContributeScore") ?? 0;
            int maxArenaReputation = battlefieldConfig["ArenaActivity"]?.Value<int>("MaxProtectedScore") ?? 0;
            AssertEqual(100, maxArenaMerit, "War Zone retail Merit cap");
            AssertEqual(2, maxArenaReputation, "War Zone retail Reputation cap");
            AssertEqual(6, heroArenaLevel, "War Zone configured Hero arena level");
            ArenaLevelTable eliteLevel = arenaLevels.Single(row => row.Name == "Elite");
            ChallengeAreaTable eliteChallenge = challenges
                .Where(row => row.ArenaLv == eliteLevel.Id && player.PlayerData.Level >= row.MinLv && player.PlayerData.Level <= row.MaxLv)
                .OrderBy(row => row.ChallengeId).First();
            ChallengeAreaTable capturedTaskChallenge = challenges.Single(row => row.ChallengeId == 14);
            CurrentTaskTable arenaResetProbeTask = TableReaderV2.Parse<CurrentTaskTable>()
                .First(task => task.Type == 10);

            Type arenaModule = RequiredAscNetGameServerType("AscNet.GameServer.Handlers.ArenaModule");
            MethodInfo reconcileArenaLogin = RequiredMethod(arenaModule, "ReconcileLogin", BindingFlags.Static | BindingFlags.NonPublic, [typeof(Session), typeof(long?)]);
            MethodInfo currentArenaActivity = RequiredMethod(arenaModule, "CurrentActivity",
                BindingFlags.Static | BindingFlags.NonPublic, [typeof(long?)]);
            MethodInfo recordArenaFight = RequiredMethod(arenaModule, "RecordFightResult", BindingFlags.Static | BindingFlags.Public, [typeof(Session), typeof(FightSettleResult)]);
            MethodInfo currentArenaTaskIds = RequiredMethod(arenaModule, "CurrentTaskIds",
                BindingFlags.Static | BindingFlags.NonPublic, [typeof(AscNet.Common.Database.Player)]);
            Type arenaStageDataset = RequiredAscNetGameServerType("AscNet.GameServer.Handlers.ArenaStageDataset");
            MethodInfo hydrateArenaStage = RequiredMethod(arenaStageDataset, "TryHydrate",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
                [typeof(int), typeof(uint), typeof(int), typeof(string), typeof(PreFightResponse.PreFightResponseFightData)]);
            MethodInfo selectArenaAreas = RequiredMethod(arenaModule, "SelectedAreas", BindingFlags.Static | BindingFlags.NonPublic,
                [typeof(int), typeof(long), typeof(ChallengeAreaTable)]);
            foreach (ArenaLevelTable rank in arenaLevels)
            {
                ChallengeAreaTable rankChallenge = challenges
                    .Where(row => row.ArenaLv == rank.Id && player.PlayerData.Level >= row.MinLv && player.PlayerData.Level <= row.MaxLv)
                    .OrderBy(row => row.ChallengeId)
                    .First();
                List<int> rankAreas = (List<int>?)selectArenaAreas.Invoke(null, [1, playerId, rankChallenge])
                    ?? throw new InvalidDataException($"War Zone {rank.Name} selection returned nil.");
                int expectedCount = rank.Id >= heroArenaLevel ? rankChallenge.DayUnlockNum + 1 : rankChallenge.DayUnlockNum;
                AssertEqual(expectedCount, rankAreas.Count, $"War Zone {rank.Name} selected area count");
                AssertEqual(rankChallenge.DayUnlockNum, rankAreas.Take(rankChallenge.DayUnlockNum).Distinct().Count(),
                    $"War Zone {rank.Name} distinct initial zones");
                List<HashSet<int>> rankGroups = rankChallenge.AreaIdGroup
                    .Where(group => !string.IsNullOrWhiteSpace(group))
                    .Select(group => group.Split('|', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToHashSet())
                    .ToList();
                int[] ungroupedRankAreaIds = rankChallenge.AreaId
                    .Where(areaId => areaId > 0 && rankGroups.All(group => !group.Contains(areaId)))
                    .Distinct()
                    .ToArray();
                foreach (int initialAreaId in rankAreas.Take(rankChallenge.DayUnlockNum))
                    AssertEqual(1, rankGroups.Count(group => group.Contains(initialAreaId)),
                        $"War Zone {rank.Name} initial area {initialAreaId} group membership");
                int[] initialGroupIndexes = rankAreas.Take(rankChallenge.DayUnlockNum)
                    .Select(areaId => rankGroups.FindIndex(group => group.Contains(areaId)))
                    .ToArray();
                AssertEqual(rankChallenge.DayUnlockNum, initialGroupIndexes.Distinct().Count(),
                    $"War Zone {rank.Name} initial areas use distinct groups");
                foreach (int areaId in rankAreas)
                {
                    AreaStageTable stage = areaStages[areaId];
                    int configuredStageId = stage.StageId[0];
                    PreFightResponse.PreFightResponseFightData firstHydration = new();
                    PreFightResponse.PreFightResponseFightData secondHydration = new();
                    AssertEqual(true, (bool)hydrateArenaStage.Invoke(null,
                        [areaId, checked((uint)configuredStageId), stage.MarkId, stage.Desc, firstHydration])!,
                        $"War Zone {rank.Name} area {areaId} first hydration");
                    AssertEqual(true, (bool)hydrateArenaStage.Invoke(null,
                        [areaId, checked((uint)configuredStageId), stage.MarkId, stage.Desc, secondHydration])!,
                        $"War Zone {rank.Name} area {areaId} second hydration");
                    JArray firstGraph = JArray.FromObject(firstHydration.NpcGroupList);
                    JArray secondGraph = JArray.FromObject(secondHydration.NpcGroupList);
                    AssertEqual(99, firstGraph.Count, $"War Zone {rank.Name} area {areaId} ordered group count");
                    AssertEqual(true, firstGraph.All(group => (group["NpcList"]?.Count() ?? 0) > 0),
                        $"War Zone {rank.Name} area {areaId} nonempty groups");
                    ((JObject)firstGraph[0]!["NpcList"]![0]!)["NpcId"] = -1;
                    if (secondGraph[0]!["NpcList"]![0]!.Value<int>("NpcId") == -1)
                        throw new InvalidDataException($"War Zone {rank.Name} area {areaId} hydration graph was shared.");
                }
                if (rank.Id >= heroArenaLevel)
                {
                    AssertEqual(1, ungroupedRankAreaIds.Length, $"War Zone {rank.Name} special-area candidate count");
                    AssertEqual(ungroupedRankAreaIds[0], rankAreas[^1], $"War Zone {rank.Name} special area last");
                }
                else if (rankAreas.Any(ungroupedRankAreaIds.Contains))
                {
                    throw new InvalidDataException($"War Zone {rank.Name} unexpectedly selected an ungrouped special area.");
                }
            }
            Type accountModule = RequiredAscNetGameServerType("AscNet.GameServer.Handlers.AccountModule");
            MethodInfo buildMedalLoginData = RequiredMethod(
                accountModule,
                "BuildMedalLoginData",
                BindingFlags.Static | BindingFlags.NonPublic,
                [typeof(AscNet.Common.Database.Player)]);
            MethodInfo buildChatBoardLoginData = RequiredMethod(
                accountModule,
                "BuildChatBoardLoginData",
                BindingFlags.Static | BindingFlags.NonPublic,
                [typeof(AscNet.Common.Database.Player)]);
            AscNet.Common.Database.Inventory inventory = CreateDrawCompatibilityInventory(playerId, []);
            AscNet.Common.Database.Character battlefieldCharacter = CreateDrawCompatibilityCharacter(playerId);
            battlefieldCharacter.Characters.Add(CreateLoginAccountCompatibilityCharacter(1_021_001, 3_021_001));
            player.PlayerData.CurrTeamId = 1;
            player.TeamGroups[1] = new TeamGroupDatum
            {
                TeamType = 1,
                TeamId = 1,
                CaptainPos = 1,
                FirstFightPos = 1,
                TeamData = new() { { 1, 1_021_001 }, { 2, 0 }, { 3, 0 } },
                TeamName = "Simulated Battlefield"
            };
            using LoopbackSessionHarness harness = new(battlefieldCharacter, player, inventory, "simulated-battlefield-compat-test");
            harness.Session.stage = CreateLoginAccountCompatibilityStage(playerId);
            player.MissionProgress.ConditionCounters[arenaResetProbeTask.Condition] = 7;
            player.MissionProgress.ClaimedTaskIds.Add(arenaResetProbeTask.Id);
            (ActivityResultNotify? initialResult, NotifyArenaActivity arenaLogin) =
                ((ActivityResultNotify?, NotifyArenaActivity))(reconcileArenaLogin.Invoke(null, [harness.Session, (long?)capturedBaseTime])
                    ?? throw new InvalidDataException("ArenaModule.ReconcileLogin returned nil."));
            AssertEqual(null, initialResult, "War Zone initial ReconcileLogin ActivityResult");
            AssertEqual(eliteLevel.Id, arenaLogin.ArenaLevel, "War Zone initial table Elite tier");
            AssertEqual(eliteChallenge.ChallengeId, arenaLogin.ChallengeId, "War Zone initial level bracket");
            AssertEqual(2, arenaLogin.UnlockCount, "War Zone dataset-backed unlock count");
            AssertEqual(player.SimulatedBattlefield.ArenaActivityNo, arenaLogin.ActivityNo, "War Zone initial activity persistence");
            AssertEqual(1, arenaLogin.ArenaIndex, "War Zone retail ArenaIndex");
            if (arenaLogin.TeamTime > capturedBaseTime || arenaLogin.ResultTime <= capturedBaseTime)
                throw new InvalidDataException("War Zone initial schedule: captured base time must fall within the current activity window.");
            AssertEqual(false, player.MissionProgress.ConditionCounters.ContainsKey(arenaResetProbeTask.Condition),
                "War Zone initial activity resets stale Arena mission progress");
            AssertEqual(false, player.MissionProgress.ClaimedTaskIds.Contains(arenaResetProbeTask.Id),
                "War Zone initial activity resets stale Arena mission claim");
            int savedTaskArenaLevel = player.SimulatedBattlefield.ArenaLevel;
            int savedTaskChallengeId = player.SimulatedBattlefield.ArenaChallengeId;
            foreach (ArenaLevelTable taskTier in arenaLevels)
            {
                ChallengeAreaTable taskChallenge = challenges
                    .Where(row => row.ArenaLv == taskTier.Id
                        && player.PlayerData.Level >= row.MinLv
                        && player.PlayerData.Level <= row.MaxLv)
                    .OrderBy(row => row.ChallengeId)
                    .First();
                player.SimulatedBattlefield.ArenaLevel = taskTier.Id;
                player.SimulatedBattlefield.ArenaChallengeId = taskChallenge.ChallengeId;
                int[] actualTaskIds = (int[])(currentArenaTaskIds.Invoke(null, [player])
                    ?? throw new InvalidDataException($"War Zone {taskTier.Name} current task IDs returned nil."));
                int[] expectedTaskIds = taskChallenge.TaskId.Where(taskId => taskId > 0).ToArray();
                if (!actualTaskIds.SequenceEqual(expectedTaskIds))
                    throw new InvalidDataException(
                        $"War Zone {taskTier.Name} task IDs: expected {string.Join(",", expectedTaskIds)}, got {string.Join(",", actualTaskIds)}.");
            }
            player.SimulatedBattlefield.ArenaLevel = savedTaskArenaLevel;
            player.SimulatedBattlefield.ArenaChallengeId = savedTaskChallengeId;
            player.SimulatedBattlefield.ArenaLevel = capturedTaskChallenge.ArenaLv;
            player.SimulatedBattlefield.ArenaChallengeId = capturedTaskChallenge.ChallengeId;
            player.SimulatedBattlefield.ArenaActivityNo = (int)(currentArenaActivity.Invoke(null, [(long?)null])
                ?? throw new InvalidDataException("ArenaModule.CurrentActivity returned nil."));

            const int unjoinedAreaPacketId = 81_000;
            InvokeRegisteredRequestHandler("AreaDataRequest", harness.Session, unjoinedAreaPacketId, new Dictionary<string, object>());
            AreaDataResponse unjoinedAreaResponse = ReadResponsePayload<AreaDataResponse>(harness, unjoinedAreaPacketId, nameof(AreaDataResponse), "War Zone unjoined AreaDataResponse");
            AssertEqual(20044029, unjoinedAreaResponse.Code, "War Zone unjoined AreaDataResponse Code");
            AssertEqual(null, unjoinedAreaResponse.AreaList, "War Zone unjoined AreaList");
            AssertEqual(null, unjoinedAreaResponse.AreaDistributeMaxPointDict, "War Zone unjoined distribution maxima");
            AssertEqual(null, unjoinedAreaResponse.GroupFightEvents, "War Zone unjoined group events");


            Type repeatChallengeModule = RequiredAscNetGameServerType("AscNet.GameServer.Handlers.RepeatChallengeModule");
            MethodInfo buildRepeatChallengeLoginData = RequiredMethod(
                repeatChallengeModule,
                "BuildLoginData",
                BindingFlags.Static | BindingFlags.Public,
                [typeof(AscNet.Common.Database.Player)]);
            NotifyRepeatChallengeData repeatChallengeLogin = buildRepeatChallengeLoginData.Invoke(null, [player]) as NotifyRepeatChallengeData
                ?? throw new InvalidDataException("RepeatChallengeModule.BuildLoginData returned nil.");
            AssertEqual(36, repeatChallengeLogin.Id, "Simulated Battlefield repeat challenge activity Id");
            AssertEqual(1, repeatChallengeLogin.ExpInfo.Level, "Simulated Battlefield initial Authority Level");
            AssertEqual(0, repeatChallengeLogin.ExpInfo.Exp, "Simulated Battlefield initial Authority EXP");
            JObject repeatChallengeChapter = JObject.FromObject(repeatChallengeLogin.RcChapters.Single());
            AssertEqual(136_001, repeatChallengeChapter.Value<int>("Id"), "Simulated Battlefield repeat challenge ChapterId");
            player.SimulatedBattlefield.RepeatChallengeCleared = true;
            player.SimulatedBattlefield.RepeatChallengeLevel = 25;
            inventory.Do(Inventory.ActionPoint, 60);
            const int repeatSweepPacketId = 81_099;
            InvokeRegisteredRequestHandler(
                nameof(SweepRequest),
                harness.Session,
                repeatSweepPacketId,
                new SweepRequest { StageId = 30_090_802, Count = 2 });
            SweepResponse repeatSweep = ReadResponsePayload<SweepResponse>(
                harness, repeatSweepPacketId, nameof(SweepResponse),
                "Simulated Battlefield auto-clear response", maxPacketsToRead: 32);
            AssertEqual(0, repeatSweep.Code, "Simulated Battlefield auto-clear code");
            AssertEqual(2, repeatSweep.SweepRewards.Count, "Simulated Battlefield auto-clear reward batches");
            AssertEqual(1, repeatSweep.SweepRewards[0].RewardGoods.Count,
                "Simulated Battlefield auto-clear visible reward goods");
            AssertEqual(0L, inventory.Items.Single(item => item.Id == Inventory.ActionPoint).Count,
                "Simulated Battlefield auto-clear action-point cost");
            AssertEqual(60L, inventory.Items.Single(item => item.Id == Inventory.TeamExp).Count,
                "Simulated Battlefield auto-clear player EXP");
            player.SimulatedBattlefield.RepeatChallengeLevel = 1;
            player.SimulatedBattlefield.RepeatChallengeExp = 0;
            player.SimulatedBattlefield.RepeatChallengeCleared = false;

            const int joinPacketId = 81_001;
            InvokeRegisteredRequestHandler("JoinActivityRequest", harness.Session, joinPacketId, new Dictionary<string, object>());
            JoinActivityResponse joinResponse = ReadResponsePayload<JoinActivityResponse>(
                harness, joinPacketId, nameof(JoinActivityResponse), "War Zone JoinActivityResponse");
            AssertEqual(0, joinResponse.Code, "War Zone JoinActivityResponse Code");
            AssertEqual(capturedTaskChallenge.ChallengeId, joinResponse.ChallengeId, "War Zone JoinActivityResponse table ChallengeId");
            AssertEqual(true, player.SimulatedBattlefield.ArenaJoined, "War Zone joined persistence");
            AssertEqual(player.SimulatedBattlefield.ArenaActivityNo, player.SimulatedBattlefield.ArenaJoinActivity, "War Zone joined activity persistence");

            const int areaPacketId = 81_002;
            InvokeRegisteredRequestHandler("AreaDataRequest", harness.Session, areaPacketId, new Dictionary<string, object>());
            AreaDataResponse areaResponse = ReadResponsePayload<AreaDataResponse>(
                harness, areaPacketId, nameof(AreaDataResponse), "War Zone joined AreaDataResponse");
            AssertEqual(0, areaResponse.Code, "War Zone joined AreaDataResponse Code");
            List<JObject> selectedAreas = JArray.FromObject(areaResponse.AreaList
                ?? throw new InvalidDataException("War Zone joined AreaDataResponse AreaList is nil.")).OfType<JObject>().ToList();
            AssertEqual(arenaLogin.UnlockCount, selectedAreas.Count, "War Zone dataset-backed selected area count");
            AssertEqual(selectedAreas.Count, areaResponse.GroupFightEvents?.Count ?? 0, "War Zone one table group event per selected area");
            int[] selectedGroupIds = areaResponse.GroupFightEvents?.ToArray()
                ?? throw new InvalidDataException("War Zone joined GroupFightEvents is nil.");
            if (selectedGroupIds.Any(groupId => !arenaGroupFightEvents.ContainsKey(groupId)))
                throw new InvalidDataException("War Zone joined GroupFightEvents contains an ID absent from ArenaGroupFightEvent.tsv.");
            int[] selectedAreaIds = selectedAreas.Select(area => area.Value<int>("AreaId")).ToArray();
            List<(string Key, int[] Areas)> availableAreaGroups = capturedTaskChallenge.AreaIdGroup
                .Where(group => !string.IsNullOrWhiteSpace(group))
                .Select(group => (Key: group, Areas: group.Split('|', StringSplitOptions.RemoveEmptyEntries)
                    .Select(value => int.TryParse(value, out int areaId) ? areaId : 0)
                    .Where(areaId => areaId > 0 && areaStages.ContainsKey(areaId)).Distinct().ToArray()))
                .Where(group => group.Areas.Length > 0).ToList();
            if (selectedAreaIds.Distinct().Count() != selectedAreaIds.Length
                || selectedAreaIds.Any(id => !areaStages.ContainsKey(id)))
                throw new InvalidDataException("War Zone selected areas must be distinct valid table AreaStage IDs.");
            // Each zone tab gets one support buff of its element (retail: Laser Alloy -> 4174 Thunderstrike, both
            // LeiDian affixes); an effect zone's two tabs get two. A Chaos tab has no Chaos support buff.
            Dictionary<int, string> supportAffix = TableReaderV2.Parse<ArenaAreaBuffDetailsTable>().ToDictionary(row => row.Id,
                row => Path.GetFileNameWithoutExtension(row.Icon ?? "").Replace("IconAffix", "").Replace("Up", ""));
            string[] elementAffix = ["", "Wuli", "Bingshuang", "Huoyan", "LeiDian", "Anneng", "Nihility", "Dianshu", "Zhanji", "Fubing", "Fenshao", "Anyan"];
            bool TabMatches(int type, long eventId) => type >= elementAffix.Length
                || (supportAffix.TryGetValue((int)eventId, out string? affix) && affix == elementAffix[type]);
            for (int index = 0; index < selectedAreaIds.Length; index++)
            {
                int[] tabs = areaStages[selectedAreaIds[index]].DistributeTypes.Where(type => type > 0).ToArray();
                int[] support = arenaGroupFightEvents[selectedGroupIds[index]].FightEvents.Where(id => id > 0).ToArray();
                AssertEqual(tabs.Length, support.Length, $"War Zone area {selectedAreaIds[index]} has one support buff per tab");
                AssertEqual(true, tabs.Length switch
                    {
                        1 => TabMatches(tabs[0], support[0]),
                        2 => (TabMatches(tabs[0], support[0]) && TabMatches(tabs[1], support[1]))
                            || (TabMatches(tabs[0], support[1]) && TabMatches(tabs[1], support[0])),
                        _ => true
                    },
                    $"War Zone area {selectedAreaIds[index]} support buffs match its elements");
            }
            if (availableAreaGroups.Count > 0 && selectedAreaIds.Any(id => availableAreaGroups.Count(group => group.Areas.Contains(id)) != 1))
                throw new InvalidDataException("War Zone selected areas must each originate from one distinct ChallengeArea.AreaIdGroup.");
            foreach (JObject area in selectedAreas)
            {
                AssertEqual(1, area["LordList"]?.Count() ?? 0, $"War Zone area {area.Value<int>("AreaId")} has no fake peers");
                AssertEqual(playerId, area["LordList"]?[0]?.Value<long>("Id") ?? 0, $"War Zone area {area.Value<int>("AreaId")} leader is current player");
            }
            Dictionary<int, int> expectedDistributionMaxima = areaStages.Values
                .Where(candidate => candidate.IsAbandoned == 0)
                .SelectMany(candidate => candidate.DistributeTypes)
                .Where(type => type > 0)
                .Distinct()
                .ToDictionary(type => type, _ => 0);
            if (!expectedDistributionMaxima.OrderBy(entry => entry.Key)
                .SequenceEqual((areaResponse.AreaDistributeMaxPointDict ?? []).OrderBy(entry => entry.Key)))
                throw new InvalidDataException("War Zone AreaDataResponse distribution maxima do not match configured AreaStage Mark rows.");
            AssertEqual(capturedTaskChallenge.DayUnlockNum, selectedAreaIds.Length,
                "War Zone all initial table groups are offered");

            int selectedAreaId = selectedAreaIds[0];
            AreaStageTable selectedAreaStage = areaStages[selectedAreaId];
            int selectedStageId = selectedAreaStage.StageId[0];
            MarkTable selectedMark = marks[selectedAreaStage.MarkId];
            const int arenaSelectIndex = 0;
            ArenaGroupFightEventTable selectedGroup = arenaGroupFightEvents[selectedGroupIds[0]];
            int selectedFightEvent = selectedGroup.FightEvents[arenaSelectIndex];
            const int arenaPreFightPacketId = 81_003;
            InvokeRegisteredRequestHandler(nameof(PreFightRequest), harness.Session, arenaPreFightPacketId, new PreFightRequest
            {
                PreFightData = new PreFightRequest.PreFightRequestPreFightData
                {
                    ChallengeCount = 1, StageId = checked((uint)selectedStageId), SelectAreaId = selectedAreaId,
                    ArenaSelectIndex = arenaSelectIndex, CardIds = [], RobotIds = []
                }
            });
            PreFightResponse arenaPreFight = ReadResponsePayload<PreFightResponse>(
                harness, arenaPreFightPacketId, nameof(PreFightResponse), "War Zone table-selected PreFightResponse");
            AssertEqual(selectedAreaId, harness.Session.fight?.PreFight.PreFightData.SelectAreaId ?? 0, "War Zone preflight carries SelectAreaId");
            AssertEqual(checked((uint)selectedStageId), arenaPreFight.FightData.StageId, "War Zone preflight StageId matches retail AreaStage.StageId[1] selector");
            const int repeatedArenaPreFightPacketId = 81_004;
            InvokeRegisteredRequestHandler(nameof(PreFightRequest), harness.Session, repeatedArenaPreFightPacketId, new PreFightRequest
            {
                PreFightData = new PreFightRequest.PreFightRequestPreFightData
                {
                    ChallengeCount = 1, StageId = checked((uint)selectedStageId), SelectAreaId = selectedAreaId,
                    ArenaSelectIndex = arenaSelectIndex, CardIds = [], RobotIds = []
                }
            });
            PreFightResponse repeatedArenaPreFight = ReadResponsePayload<PreFightResponse>(
                harness, repeatedArenaPreFightPacketId, nameof(PreFightResponse), "War Zone repeated PreFightResponse");
            PreFightResponse.PreFightResponseFightData capturedStageFirst = arenaPreFight.FightData;
            PreFightResponse.PreFightResponseFightData capturedStageSecond = repeatedArenaPreFight.FightData;
            PreFightResponse.PreFightResponseFightData directFirst = new();
            PreFightResponse.PreFightResponseFightData directSecond = new();
            AssertEqual(true, (bool)hydrateArenaStage.Invoke(null, [14, 30_080_425u, 4, areaStages[14].Desc, directFirst])!, "War Zone direct first hydration");
            AssertEqual(true, (bool)hydrateArenaStage.Invoke(null, [14, 30_080_425u, 4, areaStages[14].Desc, directSecond])!, "War Zone direct second hydration");
            List<Dictionary<string, object>> directGroups = (List<Dictionary<string, object>>)(directFirst.NpcGroupList
                ?? throw new InvalidDataException("War Zone direct NpcGroupList is nil."));
            List<object?> directNpcs = (List<object?>)directGroups[0]["NpcList"];
            ((Dictionary<string, object?>)directNpcs[0]!)["NpcId"] = -1L;
            ((Dictionary<string, object?>)(directFirst.Records
                ?? throw new InvalidDataException("War Zone direct Records is nil.")))["69"] = 1L;
            ((Dictionary<string, object?>)(directFirst.StageParams
                ?? throw new InvalidDataException("War Zone direct StageParams is nil.")))["WaveCostTimes"] = "mutated";
            JObject directSecondJson = JObject.FromObject(directSecond);
            AssertEqual(90_340, directSecondJson["NpcGroupList"]![0]!["NpcList"]![0]!.Value<int>("NpcId"), "War Zone direct NPC freshness");
            AssertEqual(-7000, directSecondJson["Records"]!.Value<int>("69"), "War Zone direct Records freshness");
            AssertEqual("[]", directSecondJson["StageParams"]!.Value<string>("WaveCostTimes"), "War Zone direct StageParams freshness");
            JArray firstGroups = JArray.FromObject(capturedStageFirst.NpcGroupList
                ?? throw new InvalidDataException("War Zone captured stage NpcGroupList is nil."));
            JArray secondGroups = JArray.FromObject(capturedStageSecond.NpcGroupList
                ?? throw new InvalidDataException("War Zone repeated captured stage NpcGroupList is nil."));
            AssertEqual(99, firstGroups.Count, "War Zone captured ordered group count");
            AssertEqual(true, firstGroups.All(group => group["NpcList"]?.Count() == 2), "War Zone every captured group has two NPCs");
            AssertIntegerList([90_340, 90_340], firstGroups[0]!["NpcList"]!.Select(npc => npc.Value<long>("NpcId")).ToArray(), "War Zone first normalized group NPC order");
            AssertIntegerList([90_420, 90_340], firstGroups[firstGroups.Count - 1]!["NpcList"]!.Select(npc => npc.Value<long>("NpcId")).ToArray(), "War Zone last normalized group NPC order");
            AssertIntegerList([760_261], firstGroups[0]!["NpcList"]![0]!["BufferIds"]!.Select(value => value.Value<long>()).ToArray(), "War Zone first normalized NPC buffers");
            AssertIntegerList([760_261], firstGroups[firstGroups.Count - 1]!["NpcList"]![0]!["BufferIds"]!.Select(value => value.Value<long>()).ToArray(), "War Zone last normalized NPC buffers");
            AssertEqual(520, firstGroups[0]!["NpcList"]![0]!.Value<int>("Level"), "War Zone first normalized NPC level");
            AssertEqual(509, firstGroups[firstGroups.Count - 1]!["NpcList"]![0]!.Value<int>("Level"), "War Zone last normalized NPC level stays flat for client wave ramp");
            AssertEqual(0, firstGroups[0]!["NpcList"]![0]!["MagicInfos"]?.Count() ?? -1, "War Zone normalized NPC empty magic info");
            AssertEqual(0, firstGroups[0]!["NpcList"]![0]!["AttrTable"]?.Count() ?? -1, "War Zone normalized NPC empty attributes");
            AssertEqual(0, firstGroups[0]!["NpcList"]![1]!["BufferIds"]?.Count() ?? -1, "War Zone normalized second NPC unbuffed");
            AssertEqual(300, capturedStageFirst.PassTimeLimit, "War Zone retail time limit");
            AssertEqual(209, capturedStageFirst.ReviseId, "War Zone retail revise id");
            AssertEqual(true, capturedStageFirst.Restartable, "War Zone retail restart behavior");
            AssertEqual(1, capturedStageFirst.FightCheckType, "War Zone retail fight check type");
            AssertEqual(60, capturedStageFirst.SegmentFightCheckSecond, "War Zone retail segmented check seconds");
            JObject firstRecords = JObject.FromObject(capturedStageFirst.Records);
            JObject secondRecords = JObject.FromObject(capturedStageSecond.Records);
            AssertEqual(21, firstRecords.Count, "War Zone retail record count");
            AssertEqual(-7000, firstRecords.Value<int>("69"), "War Zone representative negative record");
            AssertEqual(0, firstRecords.Value<int>("33"), "War Zone representative zero record");
            JObject firstStageParams = JObject.FromObject(capturedStageFirst.StageParams);
            JObject secondStageParams = JObject.FromObject(capturedStageSecond.StageParams);
            AssertEqual("[]", firstStageParams.Value<string>("WaveCostTimes"), "War Zone initial wave timings");
            AssertEqual("[]", firstStageParams.Value<string>("TimePointScore"), "War Zone initial time scores");
            AssertEqual(selectedAreaStage.MarkId.ToString(), firstStageParams.Value<string>("MarkId"), "War Zone dynamic MarkId");
            int expectedStageDistributionMaximum = (areaResponse.AreaDistributeMaxPointDict ?? [])
                .GetValueOrDefault(selectedAreaStage.DistributeTypes.First());
            AssertEqual(expectedStageDistributionMaximum.ToString(), firstStageParams.Value<string>("DistributeMaxScore"),
                "War Zone dynamic distribution maximum");
            ((Dictionary<object, object>)(capturedStageFirst.Records
                ?? throw new InvalidDataException("War Zone captured Records is nil.")))["69"] = 1;
            ((Dictionary<object, object>)(capturedStageFirst.StageParams
                ?? throw new InvalidDataException("War Zone captured StageParams is nil.")))["WaveCostTimes"] = "mutated";
            AssertEqual(-7000, secondRecords.Value<int>("69"), "War Zone repeated Records independent materialization");
            AssertEqual("[]", secondStageParams.Value<string>("WaveCostTimes"), "War Zone repeated StageParams independent materialization");
            AssertEqual(firstGroups.ToString(Formatting.None), secondGroups.ToString(Formatting.None), "War Zone repeated payload equivalence");
            ((JObject)firstGroups[0]!["NpcList"]![0]!)["NpcId"] = -1;
            AssertEqual(90_340L, secondGroups[0]!["NpcList"]![0]!.Value<long>("NpcId"), "War Zone repeated payload independent materialization");
            string arenaDatasetPath = ResourcePath("Configs", "arena_stage_data.json");
            string arenaDatasetJson = File.ReadAllText(arenaDatasetPath);
            if (arenaDatasetJson.Contains("\"FightData\"", StringComparison.Ordinal)
                || Directory.EnumerateFiles(Path.GetDirectoryName(arenaDatasetPath)!, "*PreFightResponse*", SearchOption.AllDirectories).Any())
                throw new InvalidDataException("War Zone resources must not contain a copied PreFightResponse snapshot.");
            AssertIntegerList(
                new List<long> { selectedAreaStage.BuffIds[arenaSelectIndex] }.Concat(selectedGroup.FightEvents.Where(id => id > 0).Take(1).Select(Convert.ToInt64)).ToList(),
                arenaPreFight.FightData.EventIds.Select(Convert.ToInt64).ToList(),
                "War Zone preflight selected zone buff and its support buff");

            FightSettleResult arenaSettle = new()
            {
                IsWin = true, IsForceExit = false, StageId = checked((uint)selectedStageId), FightId = repeatedArenaPreFight.FightData.FightId,
                StartFrame = 1, SettleFrame = 3825, PauseFrame = 1423, ExSkillPauseFrame = 1298,
                LeftTime = 179, DeathTotalEnemy = 58, TotalDamage = 112_965_896,
                StringToIntRecord = new Dictionary<string, int> { ["NpcGroup"] = 30 },
                NpcHpInfo = new()
                {
                    [1] = new NpcHp { Type = 1, AttrTable = new() { [1] = new Dictionary<object, object> { ["Value"] = 100, ["MaxValue"] = 100 } }, BuffIds = [] },
                    [2] = new NpcHp { Type = 3, AttrTable = new(), BuffIds = [] },
                    [3] = new NpcHp { Type = 3, AttrTable = new(), BuffIds = [] }
                }
            };
            const int arenaSettlePacketId = 81_005;
            InvokeRegisteredRequestHandler(nameof(FightSettleRequest), harness.Session, arenaSettlePacketId,
                new FightSettleRequest { Result = arenaSettle });
            bool arenaTaskPushBeforeResponse = false;
            List<NotifyTask.NotifyTaskTasks.NotifyTaskTasksTask> arenaTaskEntries = [];
            FightSettleResponse? arenaSettleResponse = null;
            for (int packetIndex = 0; packetIndex < 16 && arenaSettleResponse is null; packetIndex++)
            {
                Packet settlePacket = harness.ReadPacket($"War Zone FightSettle packet {packetIndex + 1}");
                if (settlePacket.Type == Packet.ContentType.Push)
                {
                    Packet.Push settlePush = MessagePackSerializer.Deserialize<Packet.Push>(settlePacket.Content);
                    if (settlePush.Name == nameof(NotifyTask))
                    {
                        arenaTaskPushBeforeResponse = true;
                        arenaTaskEntries.AddRange(MessagePackSerializer.Deserialize<NotifyTask>(settlePush.Content).Tasks.Tasks);
                    }
                    continue;
                }
                Packet.Response settlePacketResponse = MessagePackSerializer.Deserialize<Packet.Response>(settlePacket.Content);
                AssertEqual(arenaSettlePacketId, settlePacketResponse.Id, "War Zone FightSettleResponse packet id");
                AssertEqual(nameof(FightSettleResponse), settlePacketResponse.Name, "War Zone FightSettleResponse packet name");
                arenaSettleResponse = MessagePackSerializer.Deserialize<FightSettleResponse>(settlePacketResponse.Content);
            }
            if (arenaSettleResponse is null)
                throw new InvalidDataException("War Zone captured FightSettleResponse missing.");
            AssertEqual(true, arenaTaskPushBeforeResponse, "War Zone task push precedes FightSettleResponse");
            HashSet<int> currentArenaTaskIdsForCapture = capturedTaskChallenge.TaskId.Where(taskId => taskId > 0).ToHashSet();
            HashSet<int> currentArenaConditionIdsForCapture = TableReaderV2.Parse<CurrentTaskTable>()
                .Where(task => currentArenaTaskIdsForCapture.Contains(task.Id))
                .Select(task => task.Condition)
                .ToHashSet();
            Dictionary<int, CurrentConditionTable> arenaTaskConditions = TableReaderV2.Parse<CurrentConditionTable>()
                .Where(condition => condition.Type is 28005 or 28006
                    || (condition.Type is 28001 or 28003 && currentArenaConditionIdsForCapture.Contains(condition.Id)))
                .ToDictionary(condition => condition.Id);
            foreach (CurrentConditionTable countCondition in arenaTaskConditions.Values.Where(condition => condition.Type is 28001 or 28005))
                AssertEqual(1, player.MissionProgress.ConditionCounters.GetValueOrDefault(countCondition.Id),
                    $"War Zone accepted settle condition {countCondition.Id} count");
            NotifyTask.NotifyTaskTasks.NotifyTaskTasksTask firstCountTask = arenaTaskEntries.Last(task => task.Id == 3865);
            NotifyTask.NotifyTaskTasks.NotifyTaskTasksTask secondCountTask = arenaTaskEntries.Last(task => task.Id == 3866);
            AssertEqual(3, firstCountTask.State, "War Zone task 3865 achieved after first accepted settle");
            AssertEqual(1, secondCountTask.State, "War Zone task 3866 active after first accepted settle");
            AssertEqual(1, secondCountTask.Schedule.Single().Value, "War Zone task 3866 first settle progress");
            ArenaResult scored = arenaSettleResponse.Settle?.ArenaResult
                ?? throw new InvalidDataException("War Zone captured FightSettleResponse ArenaResult is nil.");
            Dictionary<string, double> scoreMetrics = new()
            {
                ["KillNum"] = arenaSettle.DeathTotalEnemy, ["TotalNum"] = 2, ["Hp"] = 100,
                ["LeftTime"] = 180, ["EnemyHp"] = arenaSettle.TotalDamage, ["NpcGroup"] = 30
            };
            int EvaluateMark(string? expression, int maximum)
            {
                if (string.IsNullOrWhiteSpace(expression)) return 0;
                string[] tokens = expression.Replace("+", " + ").Replace("-", " - ").Replace("*", " * ").Replace("/", " / ")
                    .Split(' ', StringSplitOptions.RemoveEmptyEntries);
                double Term(string token) => scoreMetrics.TryGetValue(token, out double found) ? found : double.TryParse(token, out double number) ? number : 0;
                double value = Term(tokens[0]);
                for (int i = 1; i + 1 < tokens.Length; i += 2)
                {
                    double rhs = Term(tokens[i + 1]);
                    value = tokens[i] switch { "+" => value + rhs, "-" => value - rhs, "*" => value * rhs, "/" => rhs == 0 ? 0 : value / rhs, _ => value };
                }
                int evaluated = value >= int.MaxValue ? int.MaxValue : (int)Math.Floor(value);
                return maximum > 0 ? Math.Clamp(evaluated, 0, maximum) : Math.Max(0, evaluated);
            }
            int expectedEnemyPoint = EvaluateMark(selectedMark.EnemyHpPoint, selectedMark.MaxEnemyHpPoint);
            int expectedMyHpPoint = EvaluateMark(selectedMark.MyHpPoint, selectedMark.MaxMyHpPoint);
            int expectedTimePoint = EvaluateMark(selectedMark.TimePoint, selectedMark.MaxTimePoint);
            int expectedNpcPoint = EvaluateMark(selectedMark.NpcGroupPoint, selectedMark.MaxNpcGroupPoint);
            int expectedPoint = Math.Clamp(expectedEnemyPoint + expectedMyHpPoint + expectedTimePoint + expectedNpcPoint, selectedMark.MinPoint, selectedMark.MaxPoint);
            AssertEqual(3_779_317, scored.Point, "War Zone captured Point");
            AssertEqual(2_259_317, scored.EnemyPoint, "War Zone captured EnemyPoint");
            AssertEqual(20_000, scored.MyHpPoint, "War Zone captured MyHpPoint");
            AssertEqual(0, scored.TimePoint, "War Zone captured TimePoint");
            AssertEqual(1_500_000, scored.NpcGroupPoint, "War Zone captured NpcGroupPoint");
            AssertEqual(100, scored.MyHpLeft, "War Zone captured HP");
            AssertEqual(58, scored.KillEnemy, "War Zone captured killed enemies");
            AssertEqual(30, scored.NpcGroup, "War Zone captured NPC group");
            AssertEqual(120, scored.FightTime, "War Zone frame-derived FightTime");
            AssertEqual(180, scored.TimeLeft, "War Zone stage-limit-derived TimeLeft");
            AssertEqual(0, scored.OldPoint, "War Zone captured OldPoint");
            AssertEqual(0, scored.OldArenaMaxPoint, "War Zone captured OldArenaMaxPoint");
            AssertEqual(3_779_317, scored.ArenaMaxPoint, "War Zone captured ArenaMaxPoint");

            // Bug regressions: zone buff keyed by ArenaSelectIndex (not all BuffIds), distinct zones/tabs, tier-scaled NPC levels.
            int savedWzLevel = player.SimulatedBattlefield.ArenaLevel;
            int savedWzChallengeId = player.SimulatedBattlefield.ArenaChallengeId;
            int wzPacketId = 81_300;
            List<int> WzSelectTier(int tier)
            {
                ChallengeAreaTable tierChallenge = challenges
                    .Where(row => row.ArenaLv == tier && player.PlayerData.Level >= row.MinLv && player.PlayerData.Level <= row.MaxLv)
                    .OrderBy(row => row.ChallengeId).First();
                player.SimulatedBattlefield.ArenaLevel = tier;
                player.SimulatedBattlefield.ArenaChallengeId = tierChallenge.ChallengeId;
                int id = wzPacketId++;
                InvokeRegisteredRequestHandler("AreaDataRequest", harness.Session, id, new Dictionary<string, object>());
                AreaDataResponse tierAreas = ReadResponsePayload<AreaDataResponse>(harness, id, nameof(AreaDataResponse), $"War Zone tier {tier} AreaDataResponse");
                return JArray.FromObject(tierAreas.AreaList!).Select(area => area.Value<int>("AreaId")).ToList();
            }
            PreFightResponse WzPreFight(int areaId, int index, List<uint>? cards = null, int generalSkill = 0)
            {
                int id = wzPacketId++;
                InvokeRegisteredRequestHandler(nameof(PreFightRequest), harness.Session, id, new PreFightRequest
                {
                    PreFightData = new PreFightRequest.PreFightRequestPreFightData
                    {
                        ChallengeCount = 1, StageId = checked((uint)areaStages[areaId].StageId[0]), SelectAreaId = areaId,
                        ArenaSelectIndex = index, CardIds = cards ?? [], RobotIds = [], GeneralSkill = generalSkill
                    }
                });
                return ReadResponsePayload<PreFightResponse>(harness, id, nameof(PreFightResponse), $"War Zone area {areaId} index {index} PreFightResponse");
            }
            long[] WzEvents(PreFightResponse response) => response.FightData.EventIds.Select(Convert.ToInt64).ToArray();
            int WzFirstNpcLevel(PreFightResponse response) =>
                JArray.FromObject(response.FightData.NpcGroupList)[0]!["NpcList"]![0]!.Value<int>("Level");

            List<int> legendAreas = WzSelectTier(7);
            AreaStageTable zoneA = areaStages[legendAreas[0]];
            AreaStageTable zoneB = areaStages[legendAreas[1]];
            AreaStageTable entropic = areaStages[legendAreas[^1]];
            AssertEqual(2, entropic.BuffIds.Count, "War Zone Entropic Distortion offers two zone tabs");
            // Entropic tabs can share a distribution type with the zone scored later (the rotation is date-driven), so restore rather than remove.
            Dictionary<int, int> savedWzDistribution = new(player.SimulatedBattlefield.ArenaDistributeMaxPoints);
            player.SimulatedBattlefield.ArenaDistributeMaxPoints[entropic.DistributeTypes[0]] = 1_111;
            player.SimulatedBattlefield.ArenaDistributeMaxPoints[entropic.DistributeTypes[1]] = 2_222;
            PreFightResponse zoneAFight = WzPreFight(zoneA.Id, 0);
            PreFightResponse zoneBFight = WzPreFight(zoneB.Id, 0);
            PreFightResponse entropicTab0 = WzPreFight(entropic.Id, 0);
            PreFightResponse entropicTab1 = WzPreFight(entropic.Id, 1);
            AssertEqual(zoneA.BuffIds[0], (int)WzEvents(zoneAFight)[0], "War Zone first zone buff is its own element buff");
            AssertEqual(zoneB.BuffIds[0], (int)WzEvents(zoneBFight)[0], "War Zone second zone buff is its own element buff");
            AssertEqual(true, WzEvents(zoneAFight)[0] != WzEvents(zoneBFight)[0], "War Zone two zones get different buffs");
            AssertEqual(true, WzEvents(zoneAFight).Length >= 1, "War Zone zone buff present");
            AssertEqual(entropic.BuffIds[0], (int)WzEvents(entropicTab0)[0], "War Zone Entropic tab 1 buff");
            AssertEqual(entropic.BuffIds[1], (int)WzEvents(entropicTab1)[0], "War Zone Entropic tab 2 buff");
            AssertEqual(false, WzEvents(entropicTab0).Take(1).Concat(WzEvents(entropicTab1).Take(1)).Distinct().Count() == 1, "War Zone Entropic tabs differ");
            AssertEqual(false, WzEvents(entropicTab0).Skip(1).Any(eventId => entropic.BuffIds.Contains((int)eventId)), "War Zone Entropic tab 1 excludes the other tab's buff");
            AssertEqual(2, WzEvents(entropicTab0).Length, "War Zone Entropic tab 1 carries one support buff");
            AssertEqual(2, WzEvents(entropicTab1).Length, "War Zone Entropic tab 2 carries one support buff");
            AssertEqual(true, WzEvents(entropicTab0)[1] != WzEvents(entropicTab1)[1], "War Zone Entropic tabs get different support buffs");
            AssertEqual("1111", JObject.FromObject(entropicTab0.FightData.StageParams).Value<string>("DistributeMaxScore"), "War Zone Entropic tab 1 distribution maximum");
            AssertEqual("2222", JObject.FromObject(entropicTab1.FightData.StageParams).Value<string>("DistributeMaxScore"), "War Zone Entropic tab 2 distribution maximum");
            AssertEqual(20044029, WzPreFight(zoneA.Id, zoneA.BuffIds.Count).Code, "War Zone out-of-range zone tab is rejected");

            // Effect/affix (General Skill) teams: retail appends the skill's fight event once per qualifying deployed member
            // (captures 12130304/30202041: GS 6 with two qualifying members -> [5006, 5006]); one event made 2+ member teams deal far less.
            List<CharacterSkillGroupTable> wzSkillGroups = TableReaderV2.Parse<CharacterSkillGroupTable>();
            List<CharacterSkillTable> wzSkillRows = TableReaderV2.Parse<CharacterSkillTable>();
            int WzSkillOwner(int skillId) => wzSkillRows
                .FirstOrDefault(row => row.SkillGroupId.Any(groupId => wzSkillGroups.Find(group => group.Id == groupId)?.SkillId.Contains(skillId) == true))?.CharacterId ?? 0;
            CharacterGeneralSkillTable wzGeneralSkill = TableReaderV2.Parse<CharacterGeneralSkillTable>()
                .First(row => row.FightEventId > 0 && row.IsSkipSkillCheck == 0
                    && row.SkillId.Where(id => id > 0).Select(WzSkillOwner).Where(owner => owner > 0).Distinct().Count() >= 2);
            List<(int Character, int SkillId, int Level)> wzMembers = [];
            for (int i = 0; i < wzGeneralSkill.SkillId.Count && wzMembers.Count < 2; i++)
            {
                int owner = wzGeneralSkill.SkillId[i] > 0 ? WzSkillOwner(wzGeneralSkill.SkillId[i]) : 0;
                if (owner > 0 && wzMembers.All(member => member.Character != owner))
                    wzMembers.Add((owner, wzGeneralSkill.SkillId[i], wzGeneralSkill.SkillLevel[i]));
            }
            foreach ((int character, int skillId, int level) in wzMembers)
                battlefieldCharacter.Characters.Add(new CharacterData { Id = (uint)character, Level = 80, SkillList = [new CharacterSkill { Id = (uint)skillId, Level = level }] });
            int wzGeneralEvent = wzGeneralSkill.FightEventId ?? 0;
            foreach (AreaStageTable zone in new[] { zoneA, zoneB })
            {
                long[] oneMember = WzEvents(WzPreFight(zone.Id, 0, [(uint)wzMembers[0].Character], wzGeneralSkill.Id));
                long[] twoMembers = WzEvents(WzPreFight(zone.Id, 0, wzMembers.Select(member => (uint)member.Character).ToList(), wzGeneralSkill.Id));
                AssertEqual(zone.BuffIds[0], (int)oneMember[0], $"War Zone area {zone.Id} general-skill team keeps the zone buff first");
                AssertEqual(1, oneMember.Count(id => id == wzGeneralEvent), $"War Zone area {zone.Id} one qualifying member adds one general-skill event");
                AssertEqual(2, twoMembers.Count(id => id == wzGeneralEvent), $"War Zone area {zone.Id} two qualifying members add two general-skill events");
                AssertEqual(oneMember.Count(id => id != wzGeneralEvent), twoMembers.Count(id => id != wzGeneralEvent), $"War Zone area {zone.Id} only the general-skill event repeats");
            }

            ChallengeAreaTable legendChallenge = challenges.Single(row => row.ChallengeId == player.SimulatedBattlefield.ArenaChallengeId);
            int legendLevel = WzFirstNpcLevel(zoneAFight);
            int heroLevel = WzFirstNpcLevel(WzPreFight(WzSelectTier(6)[0], 0));
            ChallengeAreaTable wzHeroChallenge = challenges.Single(row => row.ChallengeId == player.SimulatedBattlefield.ArenaChallengeId);
            int vanguardLevel = WzFirstNpcLevel(WzPreFight(WzSelectTier(3)[0], 0));
            ChallengeAreaTable vanguardChallenge = challenges.Single(row => row.ChallengeId == player.SimulatedBattlefield.ArenaChallengeId);
            int leaderLevel = WzFirstNpcLevel(WzPreFight(WzSelectTier(5)[0], 0));
            ChallengeAreaTable leaderChallenge = challenges.Single(row => row.ChallengeId == 14);
            AssertEqual(14, player.SimulatedBattlefield.ArenaChallengeId, "War Zone captured tier probe uses the captured challenge");
            AssertEqual(520, leaderLevel, "War Zone captured tier keeps the captured NPC level");
            double heroScoreRatio = (double)wzHeroChallenge.AvgScore / leaderChallenge.AvgScore;
            double legendScoreRatio = (double)legendChallenge.AvgScore / leaderChallenge.AvgScore;
            AssertEqual((int)Math.Round(520d * Math.Pow(heroScoreRatio, 1.75) * (wzHeroChallenge.MinWaveRate + wzHeroChallenge.MaxWaveRate) / (leaderChallenge.MinWaveRate + leaderChallenge.MaxWaveRate)), heroLevel, "War Zone Hero NPC level scales by WaveRate and AvgScore^1.75 ratio");
            AssertEqual((int)Math.Round(520d * Math.Pow(legendScoreRatio, 1.75) * (legendChallenge.MinWaveRate + legendChallenge.MaxWaveRate) / (leaderChallenge.MinWaveRate + leaderChallenge.MaxWaveRate)), legendLevel, "War Zone Legend NPC level scales by WaveRate and AvgScore^1.75 ratio");
            AssertEqual((int)Math.Round(520d * (vanguardChallenge.MinWaveRate + vanguardChallenge.MaxWaveRate) / (leaderChallenge.MinWaveRate + leaderChallenge.MaxWaveRate)), vanguardLevel, "War Zone Vanguard NPC level scales with the tier's WaveRate");
            AssertEqual(true, legendLevel > heroLevel && heroLevel > leaderLevel && leaderLevel > vanguardLevel, "War Zone tiers scale strictly upward from Vanguard through Legend");
            JArray legendGroups = JArray.FromObject(zoneAFight.FightData.NpcGroupList!);
            long legendWave1 = legendGroups[0]!["NpcList"]![0]!.Value<long>("Level");
            long legendWave99 = legendGroups[legendGroups.Count - 1]!["NpcList"]![0]!.Value<long>("Level");
            long expectedLegendWave99 = (long)Math.Round(509d * Math.Pow(legendScoreRatio, 1.75) * (legendChallenge.MinWaveRate + legendChallenge.MaxWaveRate) / (leaderChallenge.MinWaveRate + leaderChallenge.MaxWaveRate));
            AssertEqual(expectedLegendWave99, legendWave99, "War Zone Legend wave 99 stays flat (no server double-ramp) and matches tier scale");
            AssertEqual(true, legendWave1 <= 200_000L && legendWave99 <= 200_000L, "War Zone NPC levels stay within the client-ramp int32-safe clamp");
            player.SimulatedBattlefield.ArenaLevel = savedWzLevel;
            player.SimulatedBattlefield.ArenaChallengeId = savedWzChallengeId;
            player.SimulatedBattlefield.ArenaDistributeMaxPoints = savedWzDistribution;
            foreach (CurrentConditionTable scoreCondition in arenaTaskConditions.Values.Where(condition => condition.Type is 28003 or 28006))
            {
                if (scoreCondition.Type == 28006)
                    AssertEqual(scored.Point, player.MissionProgress.ConditionCounters.GetValueOrDefault(scoreCondition.Id),
                        $"War Zone weekly score condition {scoreCondition.Id} raw best Point");
                CurrentTaskTable scoreTask = TableReaderV2.Parse<CurrentTaskTable>().First(task => task.Condition == scoreCondition.Id);
                NotifyTask.NotifyTaskTasks.NotifyTaskTasksTask pushedScoreTask = arenaTaskEntries.Last(task => task.Id == (uint)scoreTask.Id);
                AssertEqual(scored.Point, pushedScoreTask.Schedule.Single().Value,
                    $"War Zone score task {scoreTask.Id} raw wire Point");
            }
            Type taskModule = RequiredAscNetGameServerType("AscNet.GameServer.Handlers.TaskModule");
            MethodInfo recordArenaResult = RequiredMethod(
                taskModule,
                "RecordArenaResult",
                BindingFlags.Static | BindingFlags.Public,
                [typeof(Session), typeof(int)]);
            HashSet<int> leaderOnlyArenaTaskIds = currentArenaTaskIdsForCapture
                .Except(eliteChallenge.TaskId.Where(taskId => taskId > 0))
                .ToHashSet();
            HashSet<int> leaderOnlyArenaConditionIds = TableReaderV2.Parse<CurrentTaskTable>()
                .Where(task => leaderOnlyArenaTaskIds.Contains(task.Id))
                .Select(task => task.Condition)
                .ToHashSet();
            long offChallengePlayerId = playerId + 50_000;
            AscNet.Common.Database.Player offChallengePlayer = CreateDrawCompatibilityPlayer(offChallengePlayerId);
            offChallengePlayer.SimulatedBattlefield = new();
            AscNet.Common.Database.Inventory offChallengeInventory = CreateDrawCompatibilityInventory(offChallengePlayerId, []);
            using (LoopbackSessionHarness offChallengeHarness = new(
                CreateDrawCompatibilityCharacter(offChallengePlayerId),
                offChallengePlayer,
                offChallengeInventory,
                "war-zone-off-challenge-task-test"))
            {
                offChallengeHarness.Session.stage = CreateLoginAccountCompatibilityStage(offChallengePlayerId);
                _ = reconcileArenaLogin.Invoke(null, [offChallengeHarness.Session, (long?)capturedBaseTime]);
                AssertEqual(eliteChallenge.ChallengeId, offChallengePlayer.SimulatedBattlefield.ArenaChallengeId,
                    "War Zone off-challenge task probe starts in Elite");
                _ = recordArenaResult.Invoke(null, [offChallengeHarness.Session, scored.Point]);
                Packet offChallengePacket = offChallengeHarness.ReadPacket("War Zone off-challenge NotifyTask");
                Packet.Push offChallengePush = MessagePackSerializer.Deserialize<Packet.Push>(offChallengePacket.Content);
                AssertEqual(nameof(NotifyTask), offChallengePush.Name, "War Zone off-challenge task push name");
                NotifyTask offChallengeTasks = MessagePackSerializer.Deserialize<NotifyTask>(offChallengePush.Content);
                if (offChallengeTasks.Tasks.Tasks.Any(task => leaderOnlyArenaTaskIds.Contains((int)task.Id)))
                    throw new InvalidDataException("War Zone Elite settle advanced Leader-only Arena tasks.");
                foreach (int conditionId in leaderOnlyArenaConditionIds)
                    AssertEqual(0, offChallengePlayer.MissionProgress.ConditionCounters.GetValueOrDefault(conditionId),
                        $"War Zone off-challenge condition {conditionId} remains zero");
            }
            _ = recordArenaResult.Invoke(null, [harness.Session, scored.Point]);
            _ = harness.ReadPacket("War Zone second accepted result NotifyTask");
            foreach (CurrentConditionTable countCondition in arenaTaskConditions.Values.Where(condition => condition.Type is 28001 or 28005))
                AssertEqual(2, player.MissionProgress.ConditionCounters.GetValueOrDefault(countCondition.Id),
                    $"War Zone second accepted result condition {countCondition.Id} count");
            _ = recordArenaResult.Invoke(null, [harness.Session, scored.Point - 1]);
            _ = harness.ReadPacket("War Zone lower accepted repeat NotifyTask");
            foreach (CurrentConditionTable scoreCondition in arenaTaskConditions.Values.Where(condition => condition.Type == 28006))
                AssertEqual(scored.Point, player.MissionProgress.ConditionCounters.GetValueOrDefault(scoreCondition.Id),
                    $"War Zone lower accepted repeat preserves weekly score condition {scoreCondition.Id}");
            AssertEqual(expectedPoint, player.SimulatedBattlefield.ArenaStageMaxPoints[checked((uint)selectedStageId)], "War Zone stage best persistence");
            AssertEqual(expectedPoint, player.SimulatedBattlefield.ArenaAreaMaxPoints[selectedAreaId], "War Zone area best persistence");
            AssertEqual(expectedPoint, player.SimulatedBattlefield.ArenaPoint, "War Zone total best persistence");
            const int scoredAreaPacketId = 81_008;
            InvokeRegisteredRequestHandler("AreaDataRequest", harness.Session, scoredAreaPacketId, new Dictionary<string, object>());
            AreaDataResponse scoredAreaResponse = ReadResponsePayload<AreaDataResponse>(
                harness, scoredAreaPacketId, nameof(AreaDataResponse), "War Zone scored AreaDataResponse");
            JObject scoredArea = JArray.FromObject(scoredAreaResponse.AreaList
                ?? throw new InvalidDataException("War Zone scored AreaDataResponse AreaList is nil.")).OfType<JObject>()
                .Single(area => area.Value<int>("AreaId") == selectedAreaId);
            int[] persistedAreaStages = scoredArea["StageInfos"]?.Values<JObject>().OfType<JObject>()
                .Select(stage => stage.Value<int>("StageId")).ToArray() ?? [];
            if (!persistedAreaStages.SequenceEqual([selectedStageId]))
                throw new InvalidDataException("War Zone scored AreaDataResponse must persist only the configured AreaStage.StageId[1].");
            AssertEqual(expectedPoint, scoredArea.Value<int>("Point"), "War Zone scored AreaDataResponse area best");
            AssertEqual(expectedPoint, scoredAreaResponse.TotalPoint, "War Zone scored AreaDataResponse total best");
            int scoredDistributionType = selectedAreaStage.DistributeTypes.First();
            AssertEqual(expectedPoint, player.SimulatedBattlefield.ArenaDistributeMaxPoints.GetValueOrDefault(scoredDistributionType),
                "War Zone persisted distribution maximum");
            AssertEqual(expectedPoint, scoredAreaResponse.AreaDistributeMaxPointDict?.GetValueOrDefault(scoredDistributionType) ?? -1,
                "War Zone scored AreaData distribution maximum");
            AssertEqual(true, (scoredAreaResponse.AreaDistributeMaxPointDict ?? [])
                .Where(entry => entry.Key != scoredDistributionType).All(entry => entry.Value == 0),
                "War Zone unscored distribution types remain zero");
            const int retryPreFightPacketId = 81_009;
            InvokeRegisteredRequestHandler(nameof(PreFightRequest), harness.Session, retryPreFightPacketId, new PreFightRequest
            {
                PreFightData = new PreFightRequest.PreFightRequestPreFightData
                {
                    ChallengeCount = 1, StageId = checked((uint)selectedStageId), SelectAreaId = selectedAreaId,
                    ArenaSelectIndex = arenaSelectIndex, CardIds = [], RobotIds = []
                }
            });
            PreFightResponse retryPreFight = ReadResponsePayload<PreFightResponse>(
                harness, retryPreFightPacketId, nameof(PreFightResponse), "War Zone lower-retry PreFightResponse");
            JObject retryStageParams = JObject.FromObject(retryPreFight.FightData.StageParams);
            AssertEqual(expectedPoint.ToString(), retryStageParams.Value<string>("DistributeMaxScore"),
                "War Zone retry PreFight persisted distribution maximum");
            arenaSettle.LeftTime = 0; arenaSettle.DeathTotalEnemy = 0; arenaSettle.TotalDamage = 0;
            arenaSettle.StringToIntRecord = new Dictionary<string, int> { ["NpcGroup"] = 0 };
            _ = recordArenaFight.Invoke(null, [harness.Session, arenaSettle]);
            AssertEqual(expectedPoint, player.SimulatedBattlefield.ArenaPoint, "War Zone lower retry preserves best");
            harness.Session.fight!.PreFight.PreFightData.SelectAreaId = 0;
            AssertEqual(null, recordArenaFight.Invoke(null, [harness.Session, arenaSettle]), "War Zone SelectAreaId zero does not score");
            harness.Session.fight.PreFight.PreFightData.SelectAreaId = int.MaxValue;
            AssertEqual(null, recordArenaFight.Invoke(null, [harness.Session, arenaSettle]), "War Zone nonselected area does not score");

            int currentRankChallengeId = player.SimulatedBattlefield.ArenaChallengeId;
            const int currentRankPacketId = 81_100;
            InvokeRegisteredRequestHandler(
                nameof(ArenaChallengeGetRankRequest),
                harness.Session,
                currentRankPacketId,
                new ArenaChallengeGetRankRequest { ChallengeId = currentRankChallengeId });
            ArenaChallengeGetRankResponse currentRankResponse = ReadResponsePayload<ArenaChallengeGetRankResponse>(
                harness,
                currentRankPacketId,
                nameof(ArenaChallengeGetRankResponse),
                "War Zone current personal rank response");
            AssertEqual(0, currentRankResponse.Code, "War Zone current personal rank Code");
            AssertEqual(currentRankChallengeId, currentRankResponse.ChallengeId, "War Zone current personal rank ChallengeId");
            AssertEqual(1, currentRankResponse.Ranking, "War Zone current personal ranking");
            AssertEqual(1, currentRankResponse.MemberCount, "War Zone current personal rank member count");
            AssertEqual(player.SimulatedBattlefield.ArenaActivityNo, currentRankResponse.Rank.ActivityId,
                "War Zone current personal rank activity");
            AssertEqual(currentRankChallengeId, currentRankResponse.Rank.ChallengeId,
                "War Zone current personal rank nested ChallengeId");
            AssertEqual(checked(player.SimulatedBattlefield.ArenaActivityNo * 10_000 + currentRankChallengeId),
                currentRankResponse.Rank.Id, "War Zone current personal rank group Id");
            ArenaChallengeRankPlayer currentRankPlayer = currentRankResponse.Rank.RankPlayer.Single();
            AssertEqual(player.PlayerData.Id, currentRankPlayer.PlayerId, "War Zone current personal rank PlayerId");
            AssertEqual(player.PlayerData.Name, currentRankPlayer.Name, "War Zone current personal rank Name");
            AssertEqual(expectedPoint, currentRankPlayer.Score, "War Zone current personal rank Score");
            AssertEqual(1, currentRankPlayer.CharacterRecords.Count, "War Zone current personal rank character records");
            AssertEqual(expectedPoint, currentRankPlayer.CharacterRecords[0].Point, "War Zone current personal rank character record point");
            AssertEqual(0L, currentRankResponse.CacheGetRankResponseTime, "War Zone current rank uncached response time");
            AssertEqual(battlefieldConfig.Value<long>("CycleSeconds"),
                currentRankResponse.EndTime - currentRankResponse.BeginTime, "War Zone current rank cycle window");

            int alternateRankChallengeId = challenges.Select(challenge => challenge.ChallengeId)
                .First(challengeId => challengeId != currentRankChallengeId);
            const int alternateRankPacketId = 81_101;
            InvokeRegisteredRequestHandler(
                nameof(ArenaChallengeGetRankRequest),
                harness.Session,
                alternateRankPacketId,
                new ArenaChallengeGetRankRequest { ChallengeId = alternateRankChallengeId });
            ArenaChallengeGetRankResponse alternateRankResponse = ReadResponsePayload<ArenaChallengeGetRankResponse>(
                harness,
                alternateRankPacketId,
                nameof(ArenaChallengeGetRankResponse),
                "War Zone alternate-tier personal rank response");
            AssertEqual(0, alternateRankResponse.Code, "War Zone alternate-tier rank Code");
            AssertEqual(alternateRankChallengeId, alternateRankResponse.ChallengeId, "War Zone alternate-tier rank ChallengeId");
            AssertEqual(0, alternateRankResponse.Ranking, "War Zone alternate-tier personal ranking");
            AssertEqual(0, alternateRankResponse.MemberCount, "War Zone alternate-tier member count");
            AssertEqual(0, alternateRankResponse.Rank.RankPlayer.Count, "War Zone alternate-tier player list");

            const int invalidRankPacketId = 81_102;
            InvokeRegisteredRequestHandler(
                nameof(ArenaChallengeGetRankRequest),
                harness.Session,
                invalidRankPacketId,
                new ArenaChallengeGetRankRequest { ChallengeId = int.MaxValue });
            ArenaChallengeGetRankResponse invalidRankResponse = ReadResponsePayload<ArenaChallengeGetRankResponse>(
                harness,
                invalidRankPacketId,
                nameof(ArenaChallengeGetRankResponse),
                "War Zone invalid personal rank response");
            AssertEqual(20044036, invalidRankResponse.Code, "War Zone invalid rank error");
            AssertEqual(0, invalidRankResponse.Rank.Id, "War Zone invalid rank group Id");
            AssertEqual(0, invalidRankResponse.Rank.RankPlayer.Count, "War Zone invalid rank player list");

            int savedRankPoint = player.SimulatedBattlefield.ArenaPoint;
            int savedRankMerit = player.SimulatedBattlefield.ArenaContributeScore;
            player.SimulatedBattlefield.ArenaPoint = 0;
            player.SimulatedBattlefield.ArenaContributeScore = maxArenaMerit;
            const int meritOnlyRankPacketId = 81_103;
            InvokeRegisteredRequestHandler(
                nameof(ArenaChallengeGetRankRequest),
                harness.Session,
                meritOnlyRankPacketId,
                new ArenaChallengeGetRankRequest { ChallengeId = currentRankChallengeId });
            ArenaChallengeGetRankResponse meritOnlyRankResponse = ReadResponsePayload<ArenaChallengeGetRankResponse>(
                harness,
                meritOnlyRankPacketId,
                nameof(ArenaChallengeGetRankResponse),
                "War Zone Merit-only personal rank response");
            AssertEqual(0, meritOnlyRankResponse.Ranking, "War Zone Merit does not create personal ranking");
            AssertEqual(0, meritOnlyRankResponse.MemberCount, "War Zone Merit does not create rank member");
            AssertEqual(0, meritOnlyRankResponse.Rank.RankPlayer.Count, "War Zone Merit-only rank player list");
            player.SimulatedBattlefield.ArenaPoint = savedRankPoint;
            player.SimulatedBattlefield.ArenaContributeScore = savedRankMerit;

            void AssertRollover(
                string tierName,
                int point,
                int contribute,
                int protection,
                bool allowPromotion,
                string caseName,
                int? activityPlayerLevel = null,
                int? settlementPlayerLevel = null)
            {
                ArenaLevelTable tier = arenaLevels.Single(row => row.Name == tierName);
                long rolloverPlayerId = playerId + 100 + tier.Id + point + protection;
                AscNet.Common.Database.Player rolloverPlayer = CreateDrawCompatibilityPlayer(rolloverPlayerId);
                if (activityPlayerLevel is int initialPlayerLevel)
                    rolloverPlayer.PlayerData.Level = initialPlayerLevel;
                rolloverPlayer.SimulatedBattlefield = new();
                AscNet.Common.Database.Inventory rolloverInventory = CreateDrawCompatibilityInventory(rolloverPlayerId, []);
                using LoopbackSessionHarness rolloverHarness = new(
                    CreateDrawCompatibilityCharacter(rolloverPlayerId), rolloverPlayer, rolloverInventory, $"war-zone-{caseName}");
                rolloverHarness.Session.stage = CreateLoginAccountCompatibilityStage(rolloverPlayerId);
                _ = reconcileArenaLogin.Invoke(null, [rolloverHarness.Session, (long?)capturedBaseTime]);
                ChallengeAreaTable oldChallenge = challenges
                    .Where(row => row.ArenaLv == tier.Id && rolloverPlayer.PlayerData.Level >= row.MinLv && rolloverPlayer.PlayerData.Level <= row.MaxLv)
                    .OrderBy(row => row.ChallengeId).First();
                if (settlementPlayerLevel is int currentPlayerLevel)
                    rolloverPlayer.PlayerData.Level = currentPlayerLevel;
                rolloverPlayer.MissionProgress.ConditionCounters[arenaResetProbeTask.Condition] = 7;
                rolloverPlayer.MissionProgress.ClaimedTaskIds.Add(arenaResetProbeTask.Id);
                rolloverPlayer.SimulatedBattlefield.ArenaLevel = tier.Id;
                rolloverPlayer.SimulatedBattlefield.ArenaChallengeId = oldChallenge.ChallengeId;
                rolloverPlayer.SimulatedBattlefield.ArenaJoined = true;
                rolloverPlayer.SimulatedBattlefield.ArenaJoinActivity = rolloverPlayer.SimulatedBattlefield.ArenaActivityNo;
                rolloverPlayer.SimulatedBattlefield.ArenaPoint = point;
                rolloverPlayer.SimulatedBattlefield.ArenaContributeScore = contribute;
                rolloverPlayer.SimulatedBattlefield.ArenaProtectedScore = protection;
                rolloverPlayer.SimulatedBattlefield.ArenaDistributeMaxPoints[4] = 123;
                List<int> orderedLevels = arenaLevels.Select(row => row.Id).Distinct().OrderBy(id => id).ToList();
                bool hasScore = point > 0;
                int rank = hasScore ? 1 : oldChallenge.JoinNum;
                int oldMerit = Math.Clamp(contribute, 0, maxArenaMerit);
                int availableReputation = Math.Clamp(protection, 0, maxArenaReputation);
                if (hasScore)
                    availableReputation = Math.Min(maxArenaReputation, availableReputation + oldChallenge.ProtectScore);
                bool promote = hasScore && oldChallenge.DanUpRank > 0 && rank <= oldChallenge.DanUpRank
                    && oldMerit >= oldChallenge.DanUpRankCostContributeScore && allowPromotion;
                bool canDemote = orderedLevels.IndexOf(tier.Id) > 0 && oldChallenge.DownRewardId > 0;
                bool keep = (hasScore && rank <= oldChallenge.DanKeepRank) || !canDemote;
                bool demotionPending = !promote && !keep;
                bool protectedKeep = demotionPending && tier.Id != orderedLevels[^1]
                    && availableReputation >= maxArenaReputation;
                bool demote = demotionPending && !protectedKeep;
                int expectedLevel = orderedLevels[Math.Clamp(
                    orderedLevels.IndexOf(tier.Id) + (promote ? 1 : demote ? -1 : 0), 0, orderedLevels.Count - 1)];
                int expectedRewardId = promote ? oldChallenge.UpRewardId : (demote ? oldChallenge.DownRewardId : oldChallenge.KeepRewardId);
                ChallengeAreaTable expectedNextChallenge = challenges
                    .Where(row => row.ArenaLv == expectedLevel
                        && rolloverPlayer.PlayerData.Level >= row.MinLv
                        && rolloverPlayer.PlayerData.Level <= row.MaxLv)
                    .OrderBy(row => row.ChallengeId)
                    .First();
                int expectedMerit = hasScore && rank <= oldChallenge.ContributeScore.Count
                    ? oldChallenge.ContributeScore[rank - 1]
                    : 0;
                int expectedContribute = Math.Min(maxArenaMerit,
                    oldMerit - (promote ? oldChallenge.DanUpRankCostContributeScore : 0) + expectedMerit);
                int expectedReputation = protectedKeep
                    ? availableReputation - maxArenaReputation
                    : availableReputation;
                long rolloverTime = arenaLogin.ResultTime + 1L;
                (ActivityResultNotify? result, NotifyArenaActivity nextActivity) =
                    ((ActivityResultNotify?, NotifyArenaActivity))(reconcileArenaLogin.Invoke(null, [rolloverHarness.Session, (long?)rolloverTime])
                        ?? throw new InvalidDataException($"War Zone {caseName} ReconcileLogin returned nil."));
                ActivityResultNotify settled = result ?? throw new InvalidDataException($"War Zone {caseName} did not emit ActivityResultNotify.");
                AssertEqual(oldChallenge.ChallengeId, settled.ChallengeId, $"War Zone {caseName} result ChallengeId");
                AssertEqual(rank, settled.GroupRank, $"War Zone {caseName} result GroupRank");
                AssertEqual(point, settled.Point, $"War Zone {caseName} result Point");
                AssertEqual(tier.Id, settled.OldArenaLevel, $"War Zone {caseName} result old tier");
                AssertEqual(expectedLevel, settled.NewArenaLevel, $"War Zone {caseName} result new tier");
                AssertEqual(expectedNextChallenge.ChallengeId, nextActivity.ChallengeId,
                    $"War Zone {caseName} next level-bracket ChallengeId");
                AssertEqual(protectedKeep, settled.IsProtected, $"War Zone {caseName} protection result");
                AssertEqual(expectedContribute, settled.ContributeScore, $"War Zone {caseName} merit result");
                AssertEqual(expectedReputation, rolloverPlayer.SimulatedBattlefield.ArenaProtectedScore,
                    $"War Zone {caseName} persisted Reputation");
                AssertEqual(expectedReputation, nextActivity.ProtectedScore,
                    $"War Zone {caseName} next activity Reputation");
                AssertEqual(expectedContribute, rolloverPlayer.SimulatedBattlefield.ArenaContributeScore,
                    $"War Zone {caseName} persisted Merit");
                AssertEqual(expectedContribute, nextActivity.ContributeScore,
                    $"War Zone {caseName} next activity Merit");
                AssertEqual(false, rolloverPlayer.MissionProgress.ConditionCounters.ContainsKey(arenaResetProbeTask.Condition),
                    $"War Zone {caseName} rollover resets Arena mission progress");
                AssertEqual(false, rolloverPlayer.MissionProgress.ClaimedTaskIds.Contains(arenaResetProbeTask.Id),
                    $"War Zone {caseName} rollover resets Arena mission claim");
                List<RewardGoodsTable> expectedRewardGoods =
                    TableReaderV2.Parse<RewardTable>().Any(reward => reward.Id == expectedRewardId)
                    ? ResolveRewardGoods(
                        expectedRewardId,
                        TableReaderV2.Parse<RewardGoodsTable>(),
                        $"War Zone {caseName} RewardId")
                    : [];
                AssertEqual(expectedRewardGoods.Count, settled.RewardGoodsList.Count, $"War Zone {caseName} reward count");
                for (int rewardIndex = 0; rewardIndex < expectedRewardGoods.Count; rewardIndex++)
                {
                    RewardGoodsTable expectedGoods = expectedRewardGoods[rewardIndex];
                    ActivityResultNotify.ActivityResultNotifyRewardGoods actualGoods = settled.RewardGoodsList[rewardIndex];
                    AssertEqual((uint)expectedGoods.Id, actualGoods.Id, $"War Zone {caseName} reward[{rewardIndex}] Id");
                    RewardType expectedRewardType = (RewardType)(expectedGoods.TemplateId / 1_000_000 + 1);
                    AssertEqual((int)expectedRewardType, actualGoods.RewardType, $"War Zone {caseName} reward[{rewardIndex}] RewardType");
                    int expectedTemplateId = expectedRewardType == RewardType.Medal
                        ? expectedGoods.Params.Single()
                        : expectedGoods.TemplateId;
                    AssertEqual(expectedTemplateId, actualGoods.TemplateId, $"War Zone {caseName} reward[{rewardIndex}] TemplateId");
                    AssertEqual(expectedGoods.Count, actualGoods.Count, $"War Zone {caseName} reward[{rewardIndex}] Count");
                    if (expectedRewardType == RewardType.Item)
                    {
                        AssertEqual((long)actualGoods.Count, rolloverInventory.Items.Single(item => item.Id == actualGoods.TemplateId).Count, $"War Zone {caseName} reward inventory mutation");
                    }
                    else if (expectedRewardType == RewardType.Medal)
                    {
                        var medal = rolloverPlayer.UnlockedMedals.Single(entry => entry.Id == expectedTemplateId);
                        AssertEqual(0L, medal.KeepTime, $"War Zone {caseName} medal permanence");
                        NotifyMedalData medalLogin = buildMedalLoginData.Invoke(null, [rolloverPlayer]) as NotifyMedalData
                            ?? throw new InvalidDataException($"War Zone {caseName} medal login payload missing.");
                        NotifyMedalData.NotifyMedalDataMedalInfo loginMedal = medalLogin.MedalInfos.Single(entry => entry.Id == expectedTemplateId);
                        AssertEqual(medal.Time, loginMedal.Time, $"War Zone {caseName} medal login persistence");
                    }
                    else if (expectedRewardType == RewardType.ChatBoard)
                    {
                        ChatBoardTable chatBoard = TableReaderV2.Parse<ChatBoardTable>().Single(row => row.Id == expectedTemplateId);
                        var unlock = rolloverPlayer.UnlockedChatBoards.Single(entry => entry.Id == expectedTemplateId);
                        AssertEqual((long)chatBoard.Duration, unlock.EndTime - unlock.GetTime, $"War Zone {caseName} chat board duration");
                        NotifyChatBoardLoginData chatBoardLogin = buildChatBoardLoginData.Invoke(null, [rolloverPlayer]) as NotifyChatBoardLoginData
                            ?? throw new InvalidDataException($"War Zone {caseName} chat board login payload missing.");
                        NotifyChatBoardLoginData.NotifyChatBoardLoginDataChatBoard loginBoard =
                            chatBoardLogin.ChatBoards.Single(entry => entry.Id == expectedTemplateId);
                        AssertEqual(unlock.EndTime, loginBoard.EndTime, $"War Zone {caseName} chat board login persistence");
                    }
                }
                AssertEqual(0, nextActivity.JoinActivity, $"War Zone {caseName} next activity unjoined");
                AssertEqual(0, rolloverPlayer.SimulatedBattlefield.ArenaPoint, $"War Zone {caseName} next activity point reset");
                AssertEqual(0, rolloverPlayer.SimulatedBattlefield.ArenaAreaMaxPoints.Count, $"War Zone {caseName} next activity area reset");
                AssertEqual(0, rolloverPlayer.SimulatedBattlefield.ArenaStageMaxPoints.Count, $"War Zone {caseName} next activity stage reset");
                AssertEqual(0, rolloverPlayer.SimulatedBattlefield.ArenaDistributeMaxPoints.Count, $"War Zone {caseName} next activity distribution reset");
                rolloverPlayer.MissionProgress.ConditionCounters[arenaResetProbeTask.Condition] = 1;
                (ActivityResultNotify? duplicate, NotifyArenaActivity duplicateActivity) =
                    ((ActivityResultNotify?, NotifyArenaActivity))(reconcileArenaLogin.Invoke(null, [rolloverHarness.Session, (long?)rolloverTime])
                        ?? throw new InvalidDataException($"War Zone {caseName} repeated ReconcileLogin returned nil."));
                AssertEqual(null, duplicate, $"War Zone {caseName} repeated login idempotence");
                AssertEqual(nextActivity.ActivityNo, duplicateActivity.ActivityNo, $"War Zone {caseName} repeated login activity stability");
                AssertEqual(1, rolloverPlayer.MissionProgress.ConditionCounters.GetValueOrDefault(arenaResetProbeTask.Condition),
                    $"War Zone {caseName} same-activity login preserves Arena mission progress");
            }

            AssertRollover("Elite", point: 1, contribute: int.MaxValue / 2, protection: 0, allowPromotion: true, "Elite promotion and Merit cap");
            AssertRollover("Leader", point: 0, contribute: 0, protection: 0, allowPromotion: false, "Leader zero-point demotion");
            AssertRollover("Leader", point: 0, contribute: 0, protection: 1, allowPromotion: false, "Leader insufficient Reputation");
            AssertRollover("Leader", point: 0, contribute: maxArenaMerit, protection: maxArenaReputation, allowPromotion: false,
                "Leader protected keep with retained Merit");
            ChallengeAreaTable heroChallenge = challenges.Where(row => row.ArenaLv == arenaLevels.Single(level => level.Name == "Hero").Id
                && player.PlayerData.Level >= row.MinLv && player.PlayerData.Level <= row.MaxLv).OrderBy(row => row.ChallengeId).First();
            AssertRollover("Hero", point: 1, contribute: heroChallenge.DanUpRankCostContributeScore, protection: 0, allowPromotion: true,
                "Hero Merit-gated promotion spend before award");
            AssertRollover("Legend", point: 1, contribute: int.MaxValue / 2, protection: 0, allowPromotion: true, "Legend retention");
            AssertRollover("Legend", point: 0, contribute: 0, protection: maxArenaReputation, allowPromotion: false,
                "Legend zero-point demotion without Merit or protection");
            AssertRollover("Elite", point: 0, contribute: 0, protection: 0, allowPromotion: false,
                "Elite level-bracket transition", activityPlayerLevel: 54, settlementPlayerLevel: 55);

            long liveRolloverPlayerId = playerId + 70_000;
            AscNet.Common.Database.Player liveRolloverPlayer = CreateDrawCompatibilityPlayer(liveRolloverPlayerId);
            liveRolloverPlayer.SimulatedBattlefield = new();
            AscNet.Common.Database.Inventory liveRolloverInventory = CreateDrawCompatibilityInventory(liveRolloverPlayerId, []);
            using (LoopbackSessionHarness liveRolloverHarness = new(
                CreateDrawCompatibilityCharacter(liveRolloverPlayerId),
                liveRolloverPlayer,
                liveRolloverInventory,
                "war-zone-live-rollover-test"))
            {
                liveRolloverHarness.Session.stage = CreateLoginAccountCompatibilityStage(liveRolloverPlayerId);
                (ActivityResultNotify? liveInitialResult, NotifyArenaActivity liveInitialActivity) =
                    ((ActivityResultNotify?, NotifyArenaActivity))(reconcileArenaLogin.Invoke(
                        null,
                        [liveRolloverHarness.Session, null])
                        ?? throw new InvalidDataException("War Zone live rollover initialization returned nil."));
                AssertEqual(null, liveInitialResult, "War Zone live rollover initial result");
                int activityStep = battlefieldConfig["ArenaActivity"]!.Value<int>("ActivityStep");
                liveRolloverPlayer.SimulatedBattlefield.ArenaActivityNo = liveInitialActivity.ActivityNo - activityStep;
                liveRolloverPlayer.SimulatedBattlefield.ArenaLevel = capturedTaskChallenge.ArenaLv;
                liveRolloverPlayer.SimulatedBattlefield.ArenaChallengeId = capturedTaskChallenge.ChallengeId;
                liveRolloverPlayer.SimulatedBattlefield.ArenaJoined = true;
                liveRolloverPlayer.SimulatedBattlefield.ArenaJoinActivity =
                    liveRolloverPlayer.SimulatedBattlefield.ArenaActivityNo;
                liveRolloverPlayer.SimulatedBattlefield.ArenaPoint = 0;
                liveRolloverPlayer.SimulatedBattlefield.ArenaContributeScore = maxArenaMerit;
                liveRolloverPlayer.SimulatedBattlefield.ArenaProtectedScore = maxArenaReputation;
                liveRolloverPlayer.MissionProgress.ConditionCounters[arenaResetProbeTask.Condition] = 1;
                liveRolloverPlayer.MissionProgress.ClaimedTaskIds.Add(arenaResetProbeTask.Id);

                const int liveRolloverPacketId = 81_104;
                InvokeRegisteredRequestHandler(
                    "ScoreQueryRequest",
                    liveRolloverHarness.Session,
                    liveRolloverPacketId,
                    new Dictionary<string, object>());
                string[] expectedLiveRolloverPushes =
                    [nameof(ActivityResultNotify), nameof(NotifyArenaActivity), nameof(NotifyTask)];
                for (int pushIndex = 0; pushIndex < expectedLiveRolloverPushes.Length; pushIndex++)
                {
                    Packet livePacket = liveRolloverHarness.ReadPacket(
                        $"War Zone live rollover push {pushIndex + 1}");
                    AssertEqual(Packet.ContentType.Push, livePacket.Type,
                        $"War Zone live rollover packet {pushIndex + 1} type");
                    Packet.Push livePush = MessagePackSerializer.Deserialize<Packet.Push>(livePacket.Content);
                    AssertEqual(expectedLiveRolloverPushes[pushIndex], livePush.Name,
                        $"War Zone live rollover push {pushIndex + 1} name");
                }
                AscNet.GameServer.Handlers.ScoreQueryResponse liveRolloverResponse =
                    ReadResponsePayload<AscNet.GameServer.Handlers.ScoreQueryResponse>(
                        liveRolloverHarness,
                        liveRolloverPacketId,
                        nameof(AscNet.GameServer.Handlers.ScoreQueryResponse),
                    "War Zone live rollover ScoreQueryResponse");
                AssertEqual(liveInitialActivity.ActivityNo, liveRolloverResponse.ActivityNo,
                    "War Zone live request advances current activity");
                AssertEqual(0, liveRolloverPlayer.SimulatedBattlefield.ArenaJoinActivity,
                    "War Zone live rollover invalidates old join");
                AssertEqual(false, liveRolloverPlayer.MissionProgress.ConditionCounters.ContainsKey(arenaResetProbeTask.Condition),
                    "War Zone live rollover resets Arena mission progress");
                AssertEqual(false, liveRolloverPlayer.MissionProgress.ClaimedTaskIds.Contains(arenaResetProbeTask.Id),
                    "War Zone live rollover resets Arena mission claim");
            }

            const int repeatChallengePreFightPacketId = 81_004;
            InvokeRegisteredRequestHandler(
                nameof(PreFightRequest),
                harness.Session,
                repeatChallengePreFightPacketId,
                new PreFightRequest
                {
                    PreFightData = new PreFightRequest.PreFightRequestPreFightData
                    {
                        ChallengeCount = 2,
                        StageId = 30_090_802,
                        CardIds = [1_021_001],
                        RobotIds = []
                    }
                });
            PreFightResponse repeatChallengePreFight = ReadResponsePayload<PreFightResponse>(
                harness,
                repeatChallengePreFightPacketId,
                nameof(PreFightResponse),
                "Simulated Battlefield PreFightResponse");
            AssertEqual(0, repeatChallengePreFight.Code, "Simulated Battlefield PreFightResponse Code");
            AssertEqual(30_090_802U, repeatChallengePreFight.FightData.StageId, "Simulated Battlefield PreFightResponse StageId");
            AssertEqual(0, repeatChallengePreFight.FightData.RebootId, "Simulated Battlefield PreFightResponse RebootId");
            List<int> repeatChallengeMonsterLevels = repeatChallengePreFight.FightData.MonsterLevel
                ?? throw new InvalidDataException("Simulated Battlefield PreFightResponse MonsterLevel was nil.");
            if (!repeatChallengeMonsterLevels.SequenceEqual([357, 252, 197]))
                throw new InvalidDataException($"Simulated Battlefield PreFightResponse MonsterLevel: expected 357,252,197, got {string.Join(",", repeatChallengeMonsterLevels)}.");
            AssertEqual(51201, Convert.ToInt32(repeatChallengePreFight.FightData.EventIds.Single()), "Simulated Battlefield Authority Level 1 effect");
            AssertEqual("2", repeatChallengePreFight.FightData.CustomData, "Simulated Battlefield two-attempt wave count");
            JArray battlefieldNpcGroups = JArray.FromObject(repeatChallengePreFight.FightData.NpcGroupList);
            AssertEqual(2, battlefieldNpcGroups.Count, "Simulated Battlefield wave count");
            AssertIntegerList(
                [91_600, 91_600, 91_610, 91_610, 91_620, 91_610, 91_620, 93_692],
                battlefieldNpcGroups.SelectMany(group => group["NpcList"]!).Select(npc => npc.Value<long>("NpcId")).ToArray(),
                "Simulated Battlefield ordered wave NPCs");
            AssertIntegerList(
                Enumerable.Repeat(301_104L, 6).ToArray(),
                battlefieldNpcGroups.SelectMany(group => group["NpcList"]!)
                    .SelectMany(npc => npc["BufferIds"]!.Select(value => value.Value<long>())).ToArray(),
                "Simulated Battlefield NPC buffers");

            const int repeatChallengeSettlePacketId = 81_006;
            InvokeRegisteredRequestHandler(
                nameof(FightSettleRequest),
                harness.Session,
                repeatChallengeSettlePacketId,
                new FightSettleRequest
                {
                    Result = new FightSettleResult
                    {
                        IsWin = true,
                        StageId = 30_090_802,
                        FightId = repeatChallengePreFight.FightData.FightId
                    }
                });
            NotifyRcExpChange? repeatExpChange = null;
            FightSettleResponse? repeatSettleResponse = null;
            for (int packetIndex = 0; packetIndex < 16 && repeatSettleResponse is null; packetIndex++)
            {
                Packet settlePacket = harness.ReadPacket($"Simulated Battlefield FightSettle packet {packetIndex + 1}");
                if (settlePacket.Type == Packet.ContentType.Push)
                {
                    Packet.Push push = MessagePackSerializer.Deserialize<Packet.Push>(settlePacket.Content);
                    if (push.Name == nameof(NotifyRcExpChange))
                        repeatExpChange = MessagePackSerializer.Deserialize<NotifyRcExpChange>(push.Content);
                    continue;
                }
                Packet.Response response = MessagePackSerializer.Deserialize<Packet.Response>(settlePacket.Content);
                AssertEqual(repeatChallengeSettlePacketId, response.Id, "Simulated Battlefield FightSettleResponse packet id");
                repeatSettleResponse = MessagePackSerializer.Deserialize<FightSettleResponse>(response.Content);
            }
            AssertEqual(0, repeatSettleResponse?.Code ?? -1, "Simulated Battlefield FightSettleResponse Code");
            int expectedRepeatExp = TableReaderV2.Parse<AscNet.Table.V2.share.fuben.repeatchallenge.RepeatChallengeStageTable>()
                .Single(row => row.Id == 30_090_802).ExpAdd * 2;
            AssertEqual(expectedRepeatExp, repeatExpChange?.ExpInfo.Exp ?? -1, "Simulated Battlefield settle EXP push");
            List<List<RewardGoods>> battlefieldRewards = repeatSettleResponse?.Settle.MultiRewardGoodsList
                ?? throw new InvalidDataException("Simulated Battlefield settlement rewards are nil.");
            AssertEqual(2, battlefieldRewards.Count, "Simulated Battlefield settlement reward groups");
            foreach (List<RewardGoods> clearRewards in battlefieldRewards)
            {
                RewardGoods reward = clearRewards.Single();
                AssertEqual(62_738, reward.TemplateId, "Simulated Battlefield settlement currency");
                AssertEqual(85, reward.Count, "Simulated Battlefield settlement currency amount");
            }

            MethodInfo recordRepeatChallengeStageClear = RequiredMethod(
                repeatChallengeModule,
                "RecordStageClear",
                BindingFlags.Static | BindingFlags.Public,
                [typeof(AscNet.Common.Database.Player), typeof(uint), typeof(int)]);
            NotifyRepeatChallengeData progressedRepeatChallengeLogin = buildRepeatChallengeLoginData.Invoke(null, [player]) as NotifyRepeatChallengeData
                ?? throw new InvalidDataException("RepeatChallengeModule.BuildLoginData returned nil after stage clear.");
            int expectedRepeatLevel = 1;
            int remainingExp = expectedRepeatExp;
            foreach (var levelRow in TableReaderV2.Parse<AscNet.Table.V2.share.fuben.repeatchallenge.RepeatChallengeLevelTable>().OrderBy(row => row.Id))
            {
                if (levelRow.UpExp <= 0 || remainingExp < levelRow.UpExp)
                    break;
                remainingExp -= levelRow.UpExp;
                expectedRepeatLevel++;
            }
            AssertEqual(expectedRepeatLevel, progressedRepeatChallengeLogin.ExpInfo.Level, "Simulated Battlefield progressed Authority Level");
            AssertEqual(expectedRepeatExp, progressedRepeatChallengeLogin.ExpInfo.Exp, "Simulated Battlefield cumulative Authority EXP");
            JObject progressedRepeatChallengeChapter = JObject.FromObject(progressedRepeatChallengeLogin.RcChapters.Single());
            int[] finishStages = progressedRepeatChallengeChapter["FinishStages"]?.Values<int>().ToArray()
                ?? throw new InvalidDataException("Simulated Battlefield progressed repeat challenge FinishStages serialized as nil.");
            if (!finishStages.SequenceEqual([30_090_802]))
                throw new InvalidDataException($"Simulated Battlefield progressed repeat challenge FinishStages: expected 30090802, got {string.Join(",", finishStages)}.");

            const int battlefieldShopPacketId = 81_007;
            InvokeRegisteredRequestHandler(
                nameof(GetShopInfoRequest),
                harness.Session,
                battlefieldShopPacketId,
                new GetShopInfoRequest { Id = 1_421 });
            GetShopInfoResponse battlefieldShop = ReadResponsePayload<GetShopInfoResponse>(
                harness,
                battlefieldShopPacketId,
                nameof(GetShopInfoResponse),
                "Simulated Battlefield shop response");
            AssertEqual(0, battlefieldShop.Code, "Simulated Battlefield shop response Code");
            AssertIntegerList(
                Enumerable.Range(147_072, 17).Select(id => (long)id).ToArray(),
                battlefieldShop.ClientShop.GoodsList.Select(goods => (long)goods.Id).ToArray(),
                "Simulated Battlefield shop goods");
            foreach ((uint shopId, int goodsCount, uint firstGoodsId, uint lastGoodsId) in new[]
            {
                (1_422U, 23, 142_030U, 147_071U),
                (1_423U, 372, 142_045U, 147_049U)
            })
            {
                int packetId = checked(81_000 + (int)shopId);
                InvokeRegisteredRequestHandler(
                    nameof(GetShopInfoRequest),
                    harness.Session,
                    packetId,
                    new GetShopInfoRequest { Id = shopId });
                GetShopInfoResponse shop = ReadResponsePayload<GetShopInfoResponse>(
                    harness,
                    packetId,
                    nameof(GetShopInfoResponse),
                    $"Simulated Battlefield shop {shopId} response");
                AssertEqual(0, shop.Code, $"Simulated Battlefield shop {shopId} Code");
                AssertEqual(goodsCount, shop.ClientShop.GoodsList.Count, $"Simulated Battlefield shop {shopId} goods count");
                AssertEqual(firstGoodsId, shop.ClientShop.GoodsList.First().Id, $"Simulated Battlefield shop {shopId} first goods");
                AssertEqual(lastGoodsId, shop.ClientShop.GoodsList.Last().Id, $"Simulated Battlefield shop {shopId} last goods");
            }
            GetShopInfoResponse.GetShopInfoResponseClientShop.GetShopInfoResponseClientShopGoods battlefieldGoods =
                battlefieldShop.ClientShop.GoodsList.First();
            GetShopInfoResponse.GetShopInfoResponseClientShop.GetShopInfoResponseClientShopGoods.GetShopInfoResponseClientShopGoodsConsume battlefieldCost =
                battlefieldGoods.ConsumeList.Single();
            AssertEqual(true, Enum.IsDefined(typeof(RewardType), battlefieldGoods.RewardGoods.RewardType),
                "Simulated Battlefield shop reward type");
            AssertEqual(true, AscNet.Common.Database.Inventory.IsValidClientItemId(battlefieldCost.Id),
                "Simulated Battlefield shop currency item");
            AssertEqual(true, battlefieldCost.Count > 0, "Simulated Battlefield shop currency cost");
            Item battlefieldCurrency = inventory.Items.FirstOrDefault(item => item.Id == battlefieldCost.Id)
                ?? new Item { Id = battlefieldCost.Id };
            if (!inventory.Items.Contains(battlefieldCurrency))
                inventory.Items.Add(battlefieldCurrency);
            battlefieldCurrency.Count = battlefieldCost.Count;
            const int battlefieldBuyPacketId = 81_008;
            InvokeRegisteredRequestHandler(
                nameof(BuyRequest),
                harness.Session,
                battlefieldBuyPacketId,
                new BuyRequest { ShopId = 1_421, GoodsId = battlefieldGoods.Id, Count = 1 });
            BuyResponse battlefieldBuy = (BuyResponse)ReadResponsePayload(
                harness,
                battlefieldBuyPacketId,
                nameof(BuyResponse),
                "Simulated Battlefield shop purchase response",
                typeof(BuyResponse),
                maxPacketsToRead: 4);
            AssertEqual(0, battlefieldBuy.Code, "Simulated Battlefield shop purchase Code");
            AssertEqual(0L, battlefieldCurrency.Count, "Simulated Battlefield shop purchase cost");

            const int progressedPreFightPacketId = 81_005;
            InvokeRegisteredRequestHandler(
                nameof(PreFightRequest),
                harness.Session,
                progressedPreFightPacketId,
                new PreFightRequest
                {
                    PreFightData = new PreFightRequest.PreFightRequestPreFightData
                    {
                        ChallengeCount = 1,
                        StageId = 30_090_802,
                        CardIds = [],
                        RobotIds = []
                    }
                });
            PreFightResponse progressedPreFight = ReadResponsePayload<PreFightResponse>(
                harness,
                progressedPreFightPacketId,
                nameof(PreFightResponse),
                "Simulated Battlefield Authority Level 2 PreFightResponse");
            int[] expectedProgressedEventIds = TableReaderV2.Parse<AscNet.Table.V2.share.fuben.repeatchallenge.RepeatChallengeLevelTable>()
                .OrderBy(row => row.Id)
                .Take(expectedRepeatLevel)
                .Select(row => row.BuffId ?? 0)
                .Where(id => id > 0)
                .ToArray();
            int[] progressedEventIds = progressedPreFight.FightData.EventIds.Select(Convert.ToInt32).ToArray();
            if (!progressedEventIds.SequenceEqual(expectedProgressedEventIds))
                throw new InvalidDataException($"Simulated Battlefield Authority Level {expectedRepeatLevel} effects: expected {string.Join(",", expectedProgressedEventIds)}, got {string.Join(",", progressedEventIds)}.");
            AssertEqual("1", progressedPreFight.FightData.CustomData, "Simulated Battlefield single-attempt wave count");
            AssertEqual(
                true,
                JToken.DeepEquals(battlefieldNpcGroups, JArray.FromObject(progressedPreFight.FightData.NpcGroupList)),
                "Simulated Battlefield waves remain stable across Authority progression");

            recordRepeatChallengeStageClear.Invoke(null, [player, 30_090_802U, 200]);
            NotifyRepeatChallengeData cappedRepeatChallengeLogin = buildRepeatChallengeLoginData.Invoke(null, [player]) as NotifyRepeatChallengeData
                ?? throw new InvalidDataException("RepeatChallengeModule.BuildLoginData returned nil at maximum Authority Level.");
            AssertEqual(25, cappedRepeatChallengeLogin.ExpInfo.Level, "Simulated Battlefield maximum Authority Level");
            AssertEqual(7_175, cappedRepeatChallengeLogin.ExpInfo.Exp, "Simulated Battlefield maximum cumulative Authority EXP");

            const int arenaDeathPreFightPacketId = 81_105;
            InvokeRegisteredRequestHandler(nameof(PreFightRequest), harness.Session, arenaDeathPreFightPacketId, new PreFightRequest
            {
                PreFightData = new PreFightRequest.PreFightRequestPreFightData
                {
                    ChallengeCount = 1, StageId = checked((uint)selectedStageId), SelectAreaId = selectedAreaId,
                    ArenaSelectIndex = arenaSelectIndex, CardIds = [], RobotIds = []
                }
            });
            PreFightResponse arenaDeathPreFight = ReadResponsePayload<PreFightResponse>(
                harness, arenaDeathPreFightPacketId, nameof(PreFightResponse), "War Zone death PreFightResponse");
            FightSettleResult arenaDeath = new()
            {
                IsWin = false, IsForceExit = false, StageId = checked((uint)selectedStageId),
                FightId = arenaDeathPreFight.FightData.FightId,
                StartFrame = 10, SettleFrame = 110, PauseFrame = 20, LeftTime = 0,
                DeathTotalEnemy = 0, TotalDamage = 0,
                StringToIntRecord = new Dictionary<string, int> { ["NpcGroup"] = 0 },
                NpcHpInfo = new()
                {
                    [1] = new NpcHp { Type = 1, AttrTable = new() { [1] = new Dictionary<object, object> { ["Value"] = 0, ["MaxValue"] = 100 } }, BuffIds = [] },
                    [2] = new NpcHp { Type = 3, AttrTable = new(), BuffIds = [] }
                }
            };
            scoreMetrics = new()
            {
                ["KillNum"] = 0, ["TotalNum"] = 1, ["Hp"] = 0,
                ["LeftTime"] = 0, ["EnemyHp"] = 0, ["NpcGroup"] = 0
            };
            int expectedDeathEnemyPoint = EvaluateMark(selectedMark.EnemyHpPoint, selectedMark.MaxEnemyHpPoint);
            int expectedDeathMyHpPoint = EvaluateMark(selectedMark.MyHpPoint, selectedMark.MaxMyHpPoint);
            int expectedDeathTimePoint = EvaluateMark(selectedMark.TimePoint, selectedMark.MaxTimePoint);
            int expectedDeathNpcPoint = EvaluateMark(selectedMark.NpcGroupPoint, selectedMark.MaxNpcGroupPoint);
            int expectedDeathPoint = Math.Clamp(
                expectedDeathEnemyPoint + expectedDeathMyHpPoint + expectedDeathTimePoint + expectedDeathNpcPoint,
                selectedMark.MinPoint,
                selectedMark.MaxPoint);
            const int arenaDeathSettlePacketId = 81_106;
            InvokeRegisteredRequestHandler(nameof(FightSettleRequest), harness.Session, arenaDeathSettlePacketId,
                new FightSettleRequest { Result = arenaDeath });
            bool arenaDeathTaskBeforeResponse = false;
            FightSettleResponse? arenaDeathResponse = null;
            for (int packetIndex = 0; packetIndex < 4 && arenaDeathResponse is null; packetIndex++)
            {
                Packet deathPacket = harness.ReadPacket($"War Zone death FightSettle packet {packetIndex + 1}");
                if (deathPacket.Type == Packet.ContentType.Push)
                {
                    Packet.Push deathPush = MessagePackSerializer.Deserialize<Packet.Push>(deathPacket.Content);
                    AssertEqual(nameof(NotifyTask), deathPush.Name, "War Zone death only advances tasks");
                    arenaDeathTaskBeforeResponse = true;
                    continue;
                }
                Packet.Response deathPacketResponse = MessagePackSerializer.Deserialize<Packet.Response>(deathPacket.Content);
                AssertEqual(arenaDeathSettlePacketId, deathPacketResponse.Id, "War Zone death FightSettleResponse packet id");
                AssertEqual(nameof(FightSettleResponse), deathPacketResponse.Name, "War Zone death FightSettleResponse packet name");
                arenaDeathResponse = MessagePackSerializer.Deserialize<FightSettleResponse>(deathPacketResponse.Content);
            }
            FightSettleResponse.FightSettleResponseSettle deathSettle = arenaDeathResponse?.Settle
                ?? throw new InvalidDataException("War Zone death FightSettleResponse missing.");
            AssertEqual(true, arenaDeathTaskBeforeResponse, "War Zone death task push precedes FightSettleResponse");
            AssertEqual(0, arenaDeathResponse.Code, "War Zone death FightSettleResponse Code");
            AssertEqual(true, deathSettle.IsWin, "War Zone death response IsWin");
            AssertEqual((long)arenaDeath.StageId, deathSettle.StageId, "War Zone death response StageId");
            AssertEqual((int)arenaDeath.LeftTime, deathSettle.LeftTime, "War Zone death response LeftTime");
            AssertEqual(JObject.FromObject(arenaDeath.NpcHpInfo).ToString(Formatting.None),
                JObject.FromObject(deathSettle.NpcHpInfo).ToString(Formatting.None), "War Zone death response NpcHpInfo");
            AssertEqual(null, deathSettle.RewardGoodsList, "War Zone death RewardGoodsList");
            AssertEqual(null, deathSettle.MultiRewardGoodsList, "War Zone death MultiRewardGoodsList");
            AssertEqual(0, deathSettle.ChallengeCount, "War Zone death ChallengeCount");
            ArenaResult deathResult = deathSettle.ArenaResult
                ?? throw new InvalidDataException("War Zone death ArenaResult is nil.");
            AssertEqual(4, deathResult.FightTime, "War Zone death frame-derived FightTime");
            AssertEqual(0, deathResult.MyHpLeft, "War Zone death MyHpLeft");
            AssertEqual(0, deathResult.TimeLeft, "War Zone death TimeLeft");
            AssertEqual(expectedDeathPoint, deathResult.Point, "War Zone death request/table-derived Point");
            AssertEqual(null, harness.Session.fight, "War Zone death clears fight");

        }

        private static void ValidateBossActivityLoginCompatibility()
        {
            using MongoCollectionOverride mongoOverride = MongoCollectionOverride.InstallForBossCompatibility(
                out _, out _);
            const long playerId = 99_701;
            AscNet.Common.Database.Player player = CreateDrawCompatibilityPlayer(playerId);
            player.SimulatedBattlefield = new() { BossRankPlatform = 2 };
            AscNet.Common.Database.Character character = CreateDrawCompatibilityCharacter(playerId);
            AscNet.Common.Database.Inventory inventory = CreateDrawCompatibilityInventory(playerId, []);
            using LoopbackSessionHarness harness = new(character, player, inventory, "boss-single-compat-test");
            harness.Session.stage = CreateLoginAccountCompatibilityStage(playerId);

            Type bossModule = RequiredAscNetGameServerType("AscNet.GameServer.Handlers.BossModule");
            List<BossActivityTable> activityBossActivities = TableReaderV2.Parse<BossActivityTable>();
            List<BossSectionTable> activityBossSections = TableReaderV2.Parse<BossSectionTable>();
            Dictionary<int, BossChallengeTable> activityBossChallenges = TableReaderV2.Parse<BossChallengeTable>()
                .ToDictionary(challenge => challenge.Id);
            (BossActivityTable Activity, ActivityScheduleEntry Schedule) activeActivity = activityBossActivities
                .Where(activity => activity.ActivityTimeId is > 0
                    && ActivityScheduleService.TryGet(activity.ActivityTimeId.Value, out _))
                .Select(activity =>
                {
                    ActivityScheduleService.TryGet(activity.ActivityTimeId!.Value, out ActivityScheduleEntry schedule);
                    return (Activity: activity, Schedule: schedule);
                })
                .OrderByDescending(candidate => candidate.Activity.Id)
                .First();
            BossSectionTable activeSection = activityBossSections
                .Where(section => section.ActivityId == activeActivity.Activity.Id
                    && player.PlayerData.Level >= section.MinLevel
                    && player.PlayerData.Level <= section.MaxLevel)
                .OrderBy(section => section.OrderId)
                .ThenBy(section => section.Id)
                .First();
            int[] activeChallengeIds = activeSection.ChallengeId.Where(id => id > 0).ToArray();
            int[] activeStageIds = activeChallengeIds
                .Select(challengeId => activityBossChallenges[challengeId].StageId)
                .ToArray();
            if (activeStageIds.Length == 0)
                throw new InvalidDataException("Boss activity table-selected section has no challenge stages.");

            MethodInfo buildActivityLoginData = RequiredMethod(
                bossModule,
                "BuildActivityLoginData",
                BindingFlags.Static | BindingFlags.NonPublic,
                [typeof(Session), typeof(DateTimeOffset?)]);
            NotifyBossActivityData? BuildActivityLogin(DateTimeOffset now) =>
                buildActivityLoginData.Invoke(null, [harness.Session, now]) as NotifyBossActivityData;
            DateTimeOffset activeNow = activeActivity.Schedule.StartTime > 0
                ? DateTimeOffset.FromUnixTimeSeconds(activeActivity.Schedule.StartTime)
                : DateTimeOffset.UnixEpoch;
            NotifyBossActivityData freshActivityLogin = BuildActivityLogin(activeNow)
                ?? throw new InvalidDataException("BossModule.BuildActivityLoginData returned nil during its table-backed activity window.");
            JObject freshActivityPayload = JObject.Parse(MessagePackSerializer.ConvertToJson(
                MessagePackSerializer.Serialize(freshActivityLogin)));
            AssertEqual(
                true,
                freshActivityPayload.Properties().Select(property => property.Name).Order(StringComparer.Ordinal).SequenceEqual(
                    ["ActivityId", "DifficultyScoreRecord", "PassStoryIds", "Schedule", "SectionId", "StageStarInfos", "StarRewardIds"]),
                "NotifyBossActivityData exact top-level keys");
            AssertEqual(activeActivity.Activity.Id,
                RequiredValue<int>(freshActivityPayload, "ActivityId", JTokenType.Integer, "fresh NotifyBossActivityData"),
                "fresh NotifyBossActivityData ActivityId");
            AssertEqual(activeSection.Id,
                RequiredValue<int>(freshActivityPayload, "SectionId", JTokenType.Integer, "fresh NotifyBossActivityData"),
                "fresh NotifyBossActivityData SectionId");
            AssertEqual(0,
                RequiredValue<int>(freshActivityPayload, "Schedule", JTokenType.Integer, "fresh NotifyBossActivityData"),
                "fresh NotifyBossActivityData Schedule");
            JArray freshStageStars = RequiredValue<JArray>(
                freshActivityPayload, "StageStarInfos", JTokenType.Array, "fresh NotifyBossActivityData");
            AssertEqual(activeStageIds.Length, freshStageStars.Count, "fresh NotifyBossActivityData StageStarInfos count");
            for (int stageIndex = 0; stageIndex < activeStageIds.Length; stageIndex++)
            {
                JObject stageStar = (JObject)freshStageStars[stageIndex]!;
                AssertEqual(activeStageIds[stageIndex],
                    RequiredValue<int>(stageStar, "StageId", JTokenType.Integer, $"fresh NotifyBossActivityData StageStarInfos[{stageIndex}]"),
                    $"fresh NotifyBossActivityData StageStarInfos[{stageIndex}].StageId");
                AssertEqual(0,
                    RequiredValue<int>(stageStar, "StarsMark", JTokenType.Integer, $"fresh NotifyBossActivityData StageStarInfos[{stageIndex}]"),
                    $"fresh NotifyBossActivityData StageStarInfos[{stageIndex}].StarsMark");
            }
            AssertEqual(0,
                RequiredValue<JArray>(freshActivityPayload, "StarRewardIds", JTokenType.Array, "fresh NotifyBossActivityData").Count,
                "fresh NotifyBossActivityData StarRewardIds count");
            AssertEqual(0,
                RequiredValue<JArray>(freshActivityPayload, "PassStoryIds", JTokenType.Array, "fresh NotifyBossActivityData").Count,
                "fresh NotifyBossActivityData PassStoryIds count");
            AssertEqual(0,
                RequiredValue<JObject>(freshActivityPayload, "DifficultyScoreRecord", JTokenType.Object, "fresh NotifyBossActivityData").Count,
                "fresh NotifyBossActivityData DifficultyScoreRecord count");

            const int activityBossStarsMark = 5;
            const int activityBossScore = 12_345;
            harness.Session.stage.AddStage(new StageDatum
            {
                StageId = activeStageIds[0],
                Passed = true,
                StarsMark = activityBossStarsMark,
                Score = activityBossScore
            });
            NotifyBossActivityData progressedActivityLogin = BuildActivityLogin(activeNow)
                ?? throw new InvalidDataException("BossModule.BuildActivityLoginData returned nil for a progressed active activity.");
            JObject progressedActivityPayload = JObject.Parse(MessagePackSerializer.ConvertToJson(
                MessagePackSerializer.Serialize(progressedActivityLogin)));
            AssertEqual(1,
                RequiredValue<int>(progressedActivityPayload, "Schedule", JTokenType.Integer, "progressed NotifyBossActivityData"),
                "progressed NotifyBossActivityData consecutive Schedule");
            JObject progressedFirstStage = (JObject)RequiredValue<JArray>(
                progressedActivityPayload, "StageStarInfos", JTokenType.Array, "progressed NotifyBossActivityData")[0]!;
            AssertEqual(activityBossStarsMark,
                RequiredValue<int>(progressedFirstStage, "StarsMark", JTokenType.Integer, "progressed NotifyBossActivityData first stage"),
                "progressed NotifyBossActivityData StarsMark");
            JObject progressedScores = RequiredValue<JObject>(
                progressedActivityPayload, "DifficultyScoreRecord", JTokenType.Object, "progressed NotifyBossActivityData");
            AssertEqual(activityBossScore,
                RequiredValue<int>(progressedScores, activeStageIds[0].ToString(CultureInfo.InvariantCulture), JTokenType.Integer,
                    "progressed NotifyBossActivityData DifficultyScoreRecord"),
                "progressed NotifyBossActivityData score");
            if (activeActivity.Schedule.EndTime > 0)
            {
                DateTimeOffset inactiveNow = DateTimeOffset.FromUnixTimeSeconds(activeActivity.Schedule.EndTime);
                AssertEqual(null, BuildActivityLogin(inactiveNow), "BossModule.BuildActivityLoginData inactive activity window");
            }
            else
            {
                IReadOnlyList<ActivityScheduleEntry> savedBossOverrides = ActivityScheduleService.TestEntries;
                try
                {
                    ActivityScheduleService.TestEntries = [new ActivityScheduleEntry(activeActivity.Schedule.Id, 1, 2, "test:expired-boss-activity")];
                    AssertEqual(null, BuildActivityLogin(activeNow), "BossModule.BuildActivityLoginData inactive activity window");
                }
                finally
                {
                    ActivityScheduleService.TestEntries = savedBossOverrides;
                }
            }

            if (ActivityScheduleService.IsOpen(activeActivity.Schedule.Id, DateTimeOffset.UtcNow))
            {
            MethodInfo doLogin = RequiredMethod(
                RequiredAscNetGameServerType("AscNet.GameServer.Handlers.AccountModule"),
                "DoLogin",
                BindingFlags.Static | BindingFlags.NonPublic,
                [typeof(Session)]);

            using (LoopbackSessionHarness activityLoginHarness = new(
                CreateDrawCompatibilityCharacter(playerId + 1),
                CreateDrawCompatibilityPlayer(playerId + 1),
                CreateDrawCompatibilityInventory(playerId + 1, []),
                "boss-activity-login-compat-test"))
            {
                activityLoginHarness.Session.stage = CreateLoginAccountCompatibilityStage(playerId + 1);
                doLogin.Invoke(null, [activityLoginHarness.Session]);
                bool sawBossActivityPush = false;
                for (int packetIndex = 0; packetIndex < 192; packetIndex++)
                {
                    Packet packet = activityLoginHarness.ReadPacket($"Boss activity login startup packet {packetIndex + 1}");
                    AssertEqual(Packet.ContentType.Push, packet.Type, "Boss activity login startup packet type");
                    Packet.Push push = MessagePackSerializer.Deserialize<Packet.Push>(packet.Content);
                    sawBossActivityPush |= push.Name == nameof(NotifyBossActivityData);
                    if (push.Name == "NotifyWheelchairManualActivityUpdate")
                        break;
                }
                AssertEqual(true, sawBossActivityPush,
                    "AccountModule.DoLogin emits NotifyBossActivityData before startup completion");
            }


            const int activityBossRefreshPacketId = 82_001;
            InvokeRegisteredRequestHandler(
                nameof(GetActivityBossDataRequest),
                harness.Session,
                activityBossRefreshPacketId,
                new GetActivityBossDataRequest());
            Packet activityBossRefreshPushPacket = harness.ReadPacket("GetActivityBossDataRequest refresh push");
            AssertEqual(Packet.ContentType.Push, activityBossRefreshPushPacket.Type, "GetActivityBossDataRequest first packet type");
            Packet.Push activityBossRefreshPush = MessagePackSerializer.Deserialize<Packet.Push>(activityBossRefreshPushPacket.Content);
            AssertEqual(nameof(NotifyBossActivityData), activityBossRefreshPush.Name, "GetActivityBossDataRequest refresh push name");
            Packet activityBossRefreshResponsePacket = harness.ReadPacket("GetActivityBossDataRequest response");
            AssertEqual(Packet.ContentType.Response, activityBossRefreshResponsePacket.Type, "GetActivityBossDataRequest response packet type");
            Packet.Response activityBossRefreshResponse = MessagePackSerializer.Deserialize<Packet.Response>(activityBossRefreshResponsePacket.Content);
            AssertEqual(activityBossRefreshPacketId, activityBossRefreshResponse.Id, "GetActivityBossDataRequest response id");
            AssertEqual(nameof(GetActivityBossDataResponse), activityBossRefreshResponse.Name, "GetActivityBossDataRequest response name");
            AssertEqual(0,
                MessagePackSerializer.Deserialize<GetActivityBossDataResponse>(activityBossRefreshResponse.Content).Code,
                "GetActivityBossDataRequest response code");
            long originalPlayerLevel = player.PlayerData.Level;
            player.PlayerData.Level = 0;
            const int inactiveActivityBossRefreshPacketId = 82_002;
            InvokeRegisteredRequestHandler(
                nameof(GetActivityBossDataRequest),
                harness.Session,
                inactiveActivityBossRefreshPacketId,
                new GetActivityBossDataRequest());
            Packet inactiveActivityBossResponsePacket = harness.ReadPacket("inactive GetActivityBossDataRequest response");
            AssertEqual(Packet.ContentType.Response, inactiveActivityBossResponsePacket.Type,
                "inactive GetActivityBossDataRequest has no refresh push");
            Packet.Response inactiveActivityBossResponse =
                MessagePackSerializer.Deserialize<Packet.Response>(inactiveActivityBossResponsePacket.Content);
            AssertEqual(inactiveActivityBossRefreshPacketId, inactiveActivityBossResponse.Id,
                "inactive GetActivityBossDataRequest response id");
            AssertEqual(1,
                MessagePackSerializer.Deserialize<GetActivityBossDataResponse>(inactiveActivityBossResponse.Content).Code,
                "inactive GetActivityBossDataRequest response code");
            player.PlayerData.Level = originalPlayerLevel;
            }
        }

        private static void ValidateBossActivityCompatibility()
        {
            ValidateBossActivityLoginCompatibility();
            using MongoCollectionOverride mongoOverride = MongoCollectionOverride.InstallForBossCompatibility(
                out _,
                out RecordingMongoCollectionProxy<AscNet.Common.Database.Stage> stageCollection);
            using MongoCollectionOverride rewardOverride = MongoCollectionOverride.InstallForDailySignInCompatibility(
                out _, out RecordingMongoCollectionProxy<AscNet.Common.Database.Character> characterCollection,
                out RecordingMongoCollectionProxy<AscNet.Common.Database.Inventory> inventoryCollection);
            BossActivityTable activity = TableReaderV2.Parse<BossActivityTable>()
                .Where(row => row.ActivityTimeId is > 0 && ActivityScheduleService.TryGet(row.ActivityTimeId.Value, out _))
                .OrderByDescending(row => row.Id).First();
            ActivityScheduleEntry[] schedules = (ActivityScheduleEntry[])ActivityScheduleService.All;
            int scheduleIndex = Array.FindIndex(schedules, row => row.Id == activity.ActivityTimeId);
            ActivityScheduleEntry originalSchedule = schedules[scheduleIndex];
            schedules[scheduleIndex] = originalSchedule with { StartTime = 0, EndTime = 0 };
            try
            {
            const long playerId = 99_711;
            const uint characterId = 1_021_001;
            AscNet.Common.Database.Player player = CreateDrawCompatibilityPlayer(playerId);
            AscNet.Common.Database.Character character = CreateDrawCompatibilityCharacter(playerId);
            character.Characters.Add(CreateLoginAccountCompatibilityCharacter(characterId, 3_021_001));
            using LoopbackSessionHarness harness = new(character, player,
                CreateDrawCompatibilityInventory(playerId, []), "boss-activity-compat-test");
            harness.Session.stage = CreateLoginAccountCompatibilityStage(playerId);
            MethodInfo buildSnapshot = RequiredMethod(
                RequiredAscNetGameServerType("AscNet.GameServer.Handlers.BossModule"), "BuildActivityLoginData",
                BindingFlags.Static | BindingFlags.NonPublic, [typeof(Session), typeof(DateTimeOffset?)]);
            JObject Snapshot() => JObject.Parse(MessagePackSerializer.ConvertToJson(MessagePackSerialize(
                typeof(NotifyBossActivityData), buildSnapshot.Invoke(null, [harness.Session, null])
                    ?? throw new InvalidDataException("Boss activity regression requires an open table-backed activity."))));
            JObject initial = Snapshot();
            MethodInfo getRewardType = RequiredMethod(
                RequiredAscNetGameServerType("AscNet.GameServer.Handlers.RewardHandler"), "GetRewardType",
                BindingFlags.Static | BindingFlags.Public, [typeof(RewardGoodsTable)]);
            RewardType GoodsType(RewardGoodsTable goods) => (RewardType)(getRewardType.Invoke(null, [goods])
                ?? throw new InvalidDataException($"Unclassified Boss activity reward {goods.Id}."));
            BossSectionTable section = TableReaderV2.Parse<BossSectionTable>()
                .Single(row => row.Id == initial.Value<int>("SectionId"));
            Dictionary<int, BossChallengeTable> challenges = TableReaderV2.Parse<BossChallengeTable>()
                .ToDictionary(row => row.Id);
            int[] stageIds = section.ChallengeId.Where(id => id > 0).Select(id => challenges[id].StageId).ToArray();
            BossStarRewardTable[] tiers = TableReaderV2.Parse<BossStarRewardTable>()
                .Where(row => section.StarRewardId.Contains(row.Id)).OrderBy(row => row.RequireStar).Take(2).ToArray();
            AssertEqual(2, tiers.Length, "Boss activity has two table-derived reward tiers");
            AssertEqual(true, stageIds.Length >= 2, "Boss activity has consecutive challenges");
            AssertEqual(0, initial.Value<int>("Schedule"), "Boss activity fresh schedule");
            List<RewardGoodsTable> goodsRows = TableReaderV2.Parse<RewardGoodsTable>();
            int packetId = 82_100;
            List<JObject> titlePushes = [];
            JArray Titles(AscNet.Common.Database.Character value) => RequiredValue<JArray>(
                JObject.FromObject(value), "ScoreTitles", JTokenType.Array, "Boss activity score titles");

            (JObject Response, List<JObject> Snapshots) ReadResult(string responseName)
            {
                titlePushes.Clear();
                List<JObject> snapshots = [];
                for (int index = 0; index < 64; index++)
                {
                    Packet packet = harness.ReadPacket($"{responseName} packet {index}");
                    if (packet.Type == Packet.ContentType.Push)
                    {
                        Packet.Push push = MessagePackSerializer.Deserialize<Packet.Push>(packet.Content);
                        if (push.Name == nameof(NotifyBossActivityData))
                            snapshots.Add(JObject.Parse(MessagePackSerializer.ConvertToJson(push.Content)));
                        if (push.Name == "NotifyScoreTitleInfo")
                            titlePushes.Add(JObject.Parse(MessagePackSerializer.ConvertToJson(push.Content)));
                        continue;
                    }
                    AssertEqual(Packet.ContentType.Response, packet.Type, $"{responseName} packet type");
                    Packet.Response response = MessagePackSerializer.Deserialize<Packet.Response>(packet.Content);
                    AssertEqual(packetId, response.Id, $"{responseName} correlation");
                    AssertEqual(responseName, response.Name, $"{responseName} name");
                    if (harness.TryReadAvailablePacket($"{responseName} unexpected packet", out _))
                        throw new InvalidDataException($"{responseName}: unexpected packet after response.");
                    return (JObject.Parse(MessagePackSerializer.ConvertToJson(response.Content)), snapshots);
                }
                throw new InvalidDataException($"Missing {responseName}.");
            }

            void Claim(int id, bool succeeds, bool alreadyCredited = false)
            {
                byte[] beforePlayer = harness.Session.player.ToBson();
                byte[] beforeInventory = harness.Session.inventory.ToBson();
                byte[] beforeCharacter = harness.Session.character.ToBson();
                InvokeRegisteredRequestHandler("BossActivityStarRewardRequest", harness.Session, ++packetId,
                    new Dictionary<string, int> { ["Id"] = id });
                (JObject response, _) = ReadResult("BossActivityStarRewardResponse");
                AssertEqual(succeeds, response.Value<int>("Code") == 0, $"Boss activity claim {id} success");
                JArray rewards = RequiredValue<JArray>(response, "RewardGoodsList", JTokenType.Array, "Boss activity claim");
                if (!succeeds)
                {
                    AssertEqual(0, rewards.Count, "Boss activity rejected claim grants nothing");
                    AssertEqual(true, beforePlayer.SequenceEqual(harness.Session.player.ToBson()),
                        "Boss activity rejected claim preserves player");
                    AssertEqual(true, beforeInventory.SequenceEqual(harness.Session.inventory.ToBson()),
                        "Boss activity rejected claim preserves inventory");
                    AssertEqual(true, beforeCharacter.SequenceEqual(harness.Session.character.ToBson()),
                        "Boss activity rejected claim preserves score titles");
                    AssertEqual(0, titlePushes.Count, "Boss activity rejected claim has no title push");
                    return;
                }
                List<RewardGoodsTable> expected = ResolveRewardGoods(tiers.Single(row => row.Id == id).RewardId,
                    goodsRows, "Boss activity star reward");
                AssertEqual(expected.Count, rewards.Count, "Boss activity exact reward count");
                Dictionary<int, long> beforeCounts = MongoDB.Bson.Serialization.BsonSerializer
                    .Deserialize<AscNet.Common.Database.Inventory>(beforeInventory).Items.ToDictionary(item => item.Id, item => item.Count);
                foreach (RewardGoodsTable goods in expected)
                {
                    JObject actual = rewards.OfType<JObject>().Single(row => row.Value<int>("Id") == goods.Id);
                    AssertEqual(goods.TemplateId, actual.Value<int>("TemplateId"), "Boss activity reward template");
                    AssertEqual(goods.Count, actual.Value<int>("Count"), "Boss activity reward amount");
                    AssertEqual((int)GoodsType(goods), actual.Value<int>("RewardType"), "Boss activity reward type");
                }
                foreach (IGrouping<int, RewardGoodsTable> group in expected
                    .Where(row => GoodsType(row) == RewardType.Item).GroupBy(row => row.TemplateId))
                    AssertEqual(beforeCounts.GetValueOrDefault(group.Key) + (alreadyCredited ? 0 : group.Sum(row => (long)row.Count)),
                        harness.Session.inventory.Items.Single(item => item.Id == group.Key).Count,
                        "Boss activity exact inventory delta");
                harness.Session.inventory = MongoDB.Bson.Serialization.BsonSerializer.Deserialize<AscNet.Common.Database.Inventory>(
                    (inventoryCollection.LastReplacement ?? throw new InvalidDataException("Boss activity inventory was not saved.")).ToBson());
                harness.Session.character = MongoDB.Bson.Serialization.BsonSerializer.Deserialize<AscNet.Common.Database.Character>(
                    (characterCollection.LastReplacement ?? throw new InvalidDataException("Boss activity character was not saved.")).ToBson());
                JArray previousTitles = Titles(MongoDB.Bson.Serialization.BsonSerializer
                    .Deserialize<AscNet.Common.Database.Character>(beforeCharacter));
                RewardGoodsTable[] collections = expected.Where(row => GoodsType(row) == RewardType.Collection).ToArray();
                AssertEqual(collections.Length == 0 ? 0 : 1, titlePushes.Count,
                    "Boss activity title update precedes successful claim response");
                foreach (RewardGoodsTable collection in collections)
                {
                    JObject? previous = previousTitles.OfType<JObject>()
                        .SingleOrDefault(row => row.Value<int>("Id") == collection.TemplateId);
                    JObject persisted = Titles(harness.Session.character).OfType<JObject>()
                        .Single(row => row.Value<int>("Id") == collection.TemplateId);
                    int expectedScore = (previous?.Value<int>("Score") ?? 0) + collection.Count;
                    AssertEqual(expectedScore, persisted.Value<int>("Score"),
                        "Boss activity collection cumulative score persists exactly once");
                    AscNet.Table.V2.share.scoretitle.ScoreTitleTable title = TableReaderV2
                        .Parse<AscNet.Table.V2.share.scoretitle.ScoreTitleTable>().Single(row => row.Id == collection.TemplateId);
                    Dictionary<int, AscNet.Table.V2.share.condition.ConditionTable> conditions = TableReaderV2
                        .Parse<AscNet.Table.V2.share.condition.ConditionTable>().ToDictionary(row => row.Id);
                    int expectedQuality = title.InitQuality;
                    for (int index = 0; index < title.QualityConditions.Count; index++)
                    {
                        AscNet.Table.V2.share.condition.ConditionTable condition = conditions[title.QualityConditions[index]];
                        AssertEqual(15103, condition.Type, "Boss activity collection quality uses score condition");
                        AssertEqual(collection.TemplateId, condition.Params[0], "Boss activity collection condition title");
                        if (expectedScore >= condition.Params[1])
                            expectedQuality = Math.Max(expectedQuality, title.Qualities[index]);
                    }
                    AssertEqual(expectedQuality, persisted.Value<int>("Quality"),
                        "Boss activity collection quality follows authoritative score thresholds");
                    if (previous is not null)
                        AssertEqual(previous.Value<long>("Time"), persisted.Value<long>("Time"),
                            "Boss activity collection repeat preserves acquisition time");
                    JObject titlePush = titlePushes.Single();
                    AssertEqual(true, titlePush.Value<bool>("IsLogined"), "Boss activity incremental title update flag");
                    JObject notified = RequiredValue<JArray>(titlePush, "Titles", JTokenType.Array, "Boss activity title push")
                        .OfType<JObject>().Single(row => row.Value<int>("Id") == collection.TemplateId);
                    AssertEqual(true, JToken.DeepEquals(persisted, notified),
                        "Boss activity title push matches durable reloaded collection state");
                }
                AssertEqual(true, Snapshot()["StarRewardIds"]!.Values<int>().Contains(id),
                    "Boss activity reloaded snapshot retains claimed ID");
            }

            JObject? FightStage(int stageId, bool win, bool expectsActivity)
            {
                InvokeRegisteredRequestHandler(nameof(PreFightRequest), harness.Session, ++packetId, new PreFightRequest
                {
                    PreFightData = new()
                    {
                        StageId = (uint)stageId, ChallengeCount = 1, CardIds = [characterId],
                        RobotIds = [], FirstFightPos = 1, CaptainPos = 1
                    }
                });
                (JObject preFight, List<JObject> deploySnapshots) = ReadResult(nameof(PreFightResponse));
                AssertEqual(0, preFight.Value<int>("Code"), "Boss activity same-session deployment accepted");
                AssertEqual(0, deploySnapshots.Count, "Boss activity deployment does not manufacture progress");
                FightSettleRequest settle = CreateMissingStageSettleRequest((uint)stageId,
                    preFight["FightData"]!.Value<long>("FightId"), playerId);
                settle.Result.IsWin = win;
                settle.Result.IsForceExit = !win;
                InvokeRegisteredRequestHandler(nameof(FightSettleRequest), harness.Session, ++packetId, settle);
                (JObject response, List<JObject> snapshots) = ReadResult(nameof(FightSettleResponse));
                AssertEqual(0, response.Value<int>("Code"), "Boss activity fight settlement accepted");
                AssertEqual(expectsActivity ? 1 : 0, snapshots.Count,
                    "Boss activity progress snapshot count before settlement response");
                if (win)
                    AssertEqual(true, (stageCollection.LastReplacement
                        ?? throw new InvalidDataException("Fight did not persist stage data.")).Stages.Values
                        .Any(row => row.StageId == stageId && row.Passed), "Fight clear persisted");
                return snapshots.SingleOrDefault();
            }

            Claim(tiers[0].Id, false);
            Claim(int.MaxValue, false);
            FightStage(stageIds[0], false, false);
            AssertEqual(0, Snapshot().Value<int>("Schedule"), "Failed challenge does not advance schedule");
            for (int stageIndex = 0; stageIndex < stageIds.Length && stageIndex * 3 < tiers[1].RequireStar; stageIndex++)
            {
                JObject progress = FightStage(stageIds[stageIndex], true, true)!;
                AssertEqual(stageIndex + 1, progress.Value<int>("Schedule"),
                    "Boss activity immediately unlocks next challenge without login");
                JArray stars = RequiredValue<JArray>(progress, "StageStarInfos", JTokenType.Array, "Boss activity live progress");
                AssertIntegerList(stageIds.Select(id => (long)id).ToArray(),
                    stars.OfType<JObject>().Select(row => row.Value<long>("StageId")).ToArray(),
                    "Boss activity live stage stars retain challenge order");
                for (int index = 0; index < stageIds.Length; index++)
                    AssertEqual(index <= stageIndex ? 7L : 0L, stars[index]!.Value<long>("StarsMark"),
                        "Boss activity live stars reflect only saved clears");
                foreach (BossStarRewardTable tier in tiers.Where(row =>
                    row.RequireStar > stageIndex * 3 && row.RequireStar <= (stageIndex + 1) * 3))
                {
                    if (tier.Id == tiers[0].Id)
                    {
                        Claim(tiers[1].Id, false);
                        Dictionary<int, long> beforeFailure = harness.Session.inventory.Items.ToDictionary(row => row.Id, row => row.Count);
                        byte[] characterBeforeFailure = harness.Session.character.ToBson();
                        characterCollection.ThrowOnReplaceOne = true;
                        bool failedSave = false;
                        try
                        {
                            InvokeRegisteredRequestHandler("BossActivityStarRewardRequest", harness.Session, ++packetId,
                                new Dictionary<string, int> { ["Id"] = tier.Id });
                        }
                        catch (InvalidDataException exception) when (exception.InnerException is MongoException)
                        {
                            failedSave = true;
                        }
                        finally { characterCollection.ThrowOnReplaceOne = false; }
                        AssertEqual(true, failedSave, "Boss activity injected partial save failure reached persistence");
                        AssertEqual(true, characterBeforeFailure.SequenceEqual(harness.Session.character.ToBson()),
                            "Boss activity failed character save leaves collection retryable");
                        if (harness.TryReadAvailablePacket("Boss activity failed save unexpected packet", out _))
                            throw new InvalidDataException("Boss activity failed save must not report success.");
                        AssertEqual(false, Snapshot()["StarRewardIds"]!.Values<int>().Contains(tier.Id),
                            "Boss activity partial save remains retryable");
                        harness.Session.inventory = MongoDB.Bson.Serialization.BsonSerializer.Deserialize<AscNet.Common.Database.Inventory>(
                            (inventoryCollection.LastReplacement ?? throw new InvalidDataException("Partial reward inventory was not saved.")).ToBson());
                        foreach (IGrouping<int, RewardGoodsTable> group in ResolveRewardGoods(tier.RewardId, goodsRows,
                            "Boss activity failed-save rewards").Where(row => GoodsType(row) == RewardType.Item)
                            .GroupBy(row => row.TemplateId))
                            AssertEqual(beforeFailure.GetValueOrDefault(group.Key) + group.Sum(row => (long)row.Count),
                                harness.Session.inventory.Items.Single(row => row.Id == group.Key).Count,
                                "Boss activity partial save durably credits goods exactly once");
                    }
                    Claim(tier.Id, true, alreadyCredited: tier.Id == tiers[0].Id);
                    Claim(tier.Id, false);
                }
            }
            AssertIntegerList(tiers.Select(row => (long)row.Id).Order().ToArray(),
                RequiredValue<JArray>(Snapshot(), "StarRewardIds", JTokenType.Array, "Boss activity claims")
                    .Select(id => id.Value<long>()).Order().ToArray(),
                "Boss activity both reward claims survive reload");
            int unrelatedStageId = TableReaderV2.Parse<StageTable>()
                .Where(row => row.StageId >= 10010000 && row.StageId < 10100000)
                .OrderBy(row => row.StageId).First(row => !stageIds.Contains(row.StageId)).StageId;
            FightStage(unrelatedStageId, true, false);
            Console.WriteLine("Boss activity compatibility passed: registered claims, partial-save retry, persisted rewards, and live next-stage progression.");
            }
            finally
            {
                schedules[scheduleIndex] = originalSchedule;
            }
        }



        private static void ValidateCurrentClientGuideTableCompatibility()
        {
            List<GuideGroupTable> guideGroups = TableReaderV2.Parse<GuideGroupTable>();
            if (guideGroups.Count <= 500)
                throw new InvalidDataException($"GuideGroupTable: expected materially more than the stale 241-row table, got {guideGroups.Count} rows.");

            int[] requiredGuideGroupIds = [100004, 64764, 64772];
            foreach (int guideGroupId in requiredGuideGroupIds)
            {
                if (!guideGroups.Any(guideGroup => guideGroup.Id == guideGroupId))
                    throw new InvalidDataException($"GuideGroupTable: missing current-client guide group id {guideGroupId}.");
            }

            List<GuideFightTable> guideFights = TableReaderV2.Parse<GuideFightTable>();
            if (!guideFights.Any(guideFight => guideFight.StageId == 10010005))
                throw new InvalidDataException("GuideFightTable: missing current tutorial stage 10010005.");
            HashSet<long> expectedSkippedGuideIds = guideGroups
                .Where(guideGroup => guideGroup.Ignore == 0 && guideGroup.RewardId == 0)
                .Select(guideGroup => (long)guideGroup.Id)
                .ToHashSet();
            HashSet<long> ignoredGuideIds = guideGroups
                .Where(guideGroup => guideGroup.Ignore != 0)
                .Select(guideGroup => (long)guideGroup.Id)
                .ToHashSet();
            HashSet<long> rewardBearingGuideIds = guideGroups
                .Where(guideGroup => guideGroup.RewardId != 0)
                .Select(guideGroup => (long)guideGroup.Id)
                .ToHashSet();
            if (expectedSkippedGuideIds.Count == 0 || ignoredGuideIds.Count == 0 || rewardBearingGuideIds.Count == 0)
                throw new InvalidDataException("GuideGroupTable: expected skippable, ignored, and reward-bearing guide groups.");

            long existingGuideMarker = guideGroups.Max(guideGroup => (long)guideGroup.Id) + 1;
            AscNet.Common.Database.Player player = CreateDrawCompatibilityPlayer(existingGuideMarker);
            player.PlayerData.GuideData = [existingGuideMarker];
            expectedSkippedGuideIds.Add(existingGuideMarker);

            MethodInfo skipCommonGuides = RequiredMethod(
                RequiredAscNetGameServerType("AscNet.GameServer.Handlers.GuideModule"),
                "SkipCommonGuides",
                BindingFlags.Static | BindingFlags.NonPublic,
                [typeof(AscNet.Common.Database.Player)]);
            skipCommonGuides.Invoke(null, [player]);

            List<long> actualGuideData = player.PlayerData.GuideData
                ?? throw new InvalidDataException("GuideModule.SkipCommonGuides cleared GuideData.");
            HashSet<long> actualGuideIds = actualGuideData.ToHashSet();
            if (!actualGuideIds.SetEquals(expectedSkippedGuideIds))
                throw new InvalidDataException("GuideModule.SkipCommonGuides: expected all and only non-ignored, rewardless GuideGroupTable ids plus the existing marker.");
            if (!actualGuideIds.Contains(existingGuideMarker))
                throw new InvalidDataException("GuideModule.SkipCommonGuides: existing guide marker was not preserved.");
            if (actualGuideIds.Overlaps(ignoredGuideIds))
                throw new InvalidDataException("GuideModule.SkipCommonGuides: added an ignored GuideGroupTable id.");
            if (actualGuideIds.Overlaps(rewardBearingGuideIds))
                throw new InvalidDataException("GuideModule.SkipCommonGuides: added a reward-bearing GuideGroupTable id.");
            if (actualGuideData.Count != actualGuideIds.Count)
                throw new InvalidDataException("GuideModule.SkipCommonGuides: added duplicate guide markers.");

            long[] firstPassGuideData = actualGuideData.ToArray();
            skipCommonGuides.Invoke(null, [player]);
            if (!player.PlayerData.GuideData.SequenceEqual(firstPassGuideData))
                throw new InvalidDataException("GuideModule.SkipCommonGuides: second invocation was not idempotent.");
            HashSet<int> guideCompletionIds = TableReaderV2.Parse<GuideCompleteTable>()
                .Select(guideCompletion => guideCompletion.Id)
                .ToHashSet();
            GuideGroupTable eligibleGuide = guideGroups.First(guideGroup =>
                guideGroup.RewardId == 0 && guideCompletionIds.Contains(guideGroup.CompleteId));
            const long guideCompletePlayerId = 88_100;
            using MongoCollectionOverride mongoOverride =
                MongoCollectionOverride.InstallForDailySignInCompatibility(
                    out RecordingMongoCollectionProxy<AscNet.Common.Database.Player> playerCollection,
                    out _,
                    out _);
            AscNet.Common.Database.Player guideCompletePlayer =
                CreateDrawCompatibilityPlayer(guideCompletePlayerId);
            using LoopbackSessionHarness guideCompleteHarness = new(
                CreateDrawCompatibilityCharacter(guideCompletePlayerId),
                guideCompletePlayer,
                CreateDrawCompatibilityInventory(guideCompletePlayerId, []),
                "guide-complete-table-compat");
            InvokeRegisteredRequestHandler(
                nameof(GuideCompleteRequest),
                guideCompleteHarness.Session,
                88_100,
                new GuideCompleteRequest { GuideGroupId = eligibleGuide.Id });
            NotifyGuide guideNotify = ReadPushPayload<NotifyGuide>(
                guideCompleteHarness,
                nameof(NotifyGuide),
                "GuideComplete table-backed first packet");
            AssertEqual(eligibleGuide.Id, guideNotify.GuideGroupId,
                "GuideComplete table-backed notified GuideGroupId");
            GuideCompleteResponse guideCompleteResponse =
                ReadResponsePayload<GuideCompleteResponse>(
                    guideCompleteHarness,
                    88_100,
                    nameof(GuideCompleteResponse),
                    "GuideComplete table-backed response");
            AssertEqual(0, guideCompleteResponse.Code,
                "GuideComplete table-backed response Code");
            AssertEqual(true, guideCompletePlayer.PlayerData.GuideData.Contains(eligibleGuide.Id),
                "GuideComplete table-backed persisted GuideGroupId");
            AssertEqual(1, playerCollection.ReplaceOneCalls,
                "GuideComplete table-backed persistence count");

            InvokeRegisteredRequestHandler(
                nameof(GuideCompleteRequest),
                guideCompleteHarness.Session,
                88_101,
                new GuideCompleteRequest { GuideGroupId = guideGroups.Max(guideGroup => guideGroup.Id) + 1 });
            GuideCompleteResponse invalidGuideCompleteResponse =
                ReadResponsePayload<GuideCompleteResponse>(
                    guideCompleteHarness,
                    88_101,
                    nameof(GuideCompleteResponse),
                    "GuideComplete invalid response");
            AssertEqual(1, invalidGuideCompleteResponse.Code, "GuideComplete invalid response Code");
            AssertNoAvailablePacket(guideCompleteHarness, "GuideComplete invalid request");
            Dictionary<int, GuideCompleteTable> completionRows = TableReaderV2.Parse<GuideCompleteTable>()
                .ToDictionary(completion => completion.Id);
            List<(GuideGroupTable Guide, GuideCompleteTable Completion)> stageAndCourseGuides = guideGroups
                .Where(guide => guide.RewardId == 0 && completionRows.ContainsKey(guide.CompleteId))
                .Select(guide => (Guide: guide, Completion: completionRows[guide.CompleteId]))
                .Where(entry => entry.Completion.Param.Count >= 2
                    && entry.Completion.Param[0] is 2 or 12)
                .ToList();
            (GuideGroupTable Guide, GuideCompleteTable Completion) reconciledGuide =
                stageAndCourseGuides.Single(entry => entry.Completion.Param[0] == 2);
            (GuideGroupTable Guide, GuideCompleteTable Completion) unreconciledGuide =
                stageAndCourseGuides.Single(entry => entry.Completion.Param[0] == 12);
            const long reconcilePlayerId = 88_150;
            AscNet.Common.Database.Player reconcilePlayer = CreateDrawCompatibilityPlayer(reconcilePlayerId);
            AscNet.Common.Database.Stage reconcileStage = CreateLoginAccountCompatibilityStage(reconcilePlayerId);
            reconcileStage.AddStage(new StageDatum
            {
                StageId = reconciledGuide.Completion.Param[1],
                Passed = true
            });
            reconcileStage.AddStage(new StageDatum
            {
                StageId = unreconciledGuide.Completion.Param[1],
                Passed = true
            });
            MethodInfo reconcileStageCompletedGuides = RequiredMethod(
                RequiredAscNetGameServerType("AscNet.GameServer.Handlers.GuideModule"),
                "ReconcileStageCompletedGuides",
                BindingFlags.Static | BindingFlags.NonPublic,
                [typeof(AscNet.Common.Database.Player), typeof(AscNet.Common.Database.Stage)]);
            using (MongoCollectionOverride reconcileMongo =
                   MongoCollectionOverride.InstallForDailySignInCompatibility(
                       out RecordingMongoCollectionProxy<AscNet.Common.Database.Player> reconcilePlayerSaves,
                       out _,
                       out _))
            {
                reconcileStageCompletedGuides.Invoke(null, [reconcilePlayer, reconcileStage]);
                AssertEqual(true, reconcilePlayer.PlayerData.GuideData.Contains(reconciledGuide.Guide.Id),
                    "Guide login reconciliation records passed-stage guide");
                AssertEqual(false, reconcilePlayer.PlayerData.GuideData.Contains(unreconciledGuide.Guide.Id),
                    "Guide login reconciliation leaves passed but unclaimed course guide incomplete");
                AssertEqual(1, reconcilePlayerSaves.ReplaceOneCalls,
                    "Guide login reconciliation persists once");

                reconcileStageCompletedGuides.Invoke(null, [reconcilePlayer, reconcileStage]);
                AssertEqual(1, reconcilePlayerSaves.ReplaceOneCalls,
                    "Guide login reconciliation is idempotent");

                reconcileStage.Course.Add(checked((uint)unreconciledGuide.Completion.Param[1]));
                reconcileStage = MongoDB.Bson.Serialization.BsonSerializer.Deserialize<AscNet.Common.Database.Stage>(
                    reconcileStage.ToBson());
                reconcilePlayer = MongoDB.Bson.Serialization.BsonSerializer.Deserialize<AscNet.Common.Database.Player>(
                    reconcilePlayer.ToBson());
                reconcileStageCompletedGuides.Invoke(null, [reconcilePlayer, reconcileStage]);
                AssertEqual(true, reconcilePlayer.PlayerData.GuideData.Contains(unreconciledGuide.Guide.Id),
                    "Guide relog completes a persisted claimed course");
                reconcileStageCompletedGuides.Invoke(null, [reconcilePlayer, reconcileStage]);
                AssertEqual(1, reconcilePlayer.PlayerData.GuideData.Count(id => id == unreconciledGuide.Guide.Id),
                    "Guide course reconciliation retry does not duplicate completion");
                AssertEqual(2, reconcilePlayerSaves.ReplaceOneCalls,
                    "Guide claimed course reconciliation persists once");
            }

            ValidateMainLineLastPassStageProgression();
        }

        private static void ValidateMainLineLastPassStageProgression()
        {
            List<MainLineChapterTable> chapters = TableReaderV2.Parse<MainLineChapterTable>()
                .Where(chapter => chapter.ChapterId >= 1001 && chapter.StageId.Any(stageId => stageId > 0))
                .OrderBy(chapter => chapter.ChapterId)
                .Take(2)
                .ToList();
            if (chapters.Count != 2)
                throw new InvalidDataException("Mainline last-pass progression requires two configured chapters.");
            Dictionary<int, GuideCompleteTable> guideCompletions = TableReaderV2.Parse<GuideCompleteTable>()
                .ToDictionary(completion => completion.Id);
            List<(GuideGroupTable Guide, GuideCompleteTable Completion)> stageAndCourseGuides =
                TableReaderV2.Parse<GuideGroupTable>()
                    .Where(guide => guide.RewardId == 0 && guideCompletions.ContainsKey(guide.CompleteId))
                    .Select(guide => (Guide: guide, Completion: guideCompletions[guide.CompleteId]))
                    .Where(entry => entry.Completion.Param.Count >= 2
                        && entry.Completion.Param[0] is 2 or 12
                        && entry.Completion.Param[1] > 0)
                    .ToList();
            if (stageAndCourseGuides.Count < 2)
                throw new InvalidDataException("Guide completion requires configured stage and course conditions.");

            uint matchingGuideStageId = checked((uint)chapters[0].StageId.First(stageId => stageId > 0));
            (GuideGroupTable Guide, GuideCompleteTable Completion) matchingGuide =
                stageAndCourseGuides.Single(entry => entry.Completion.Param[0] == 2
                    && entry.Completion.Param[1] == matchingGuideStageId);
            (GuideGroupTable Guide, GuideCompleteTable Completion) nonmatchingGuide =
                stageAndCourseGuides.Single(entry => entry.Completion.Param[0] == 12);


            const long uid = 88_200;
            using MongoCollectionOverride mongo =
                MongoCollectionOverride.InstallForBossCompatibility(out var guidePlayerSaves, out _);
            AscNet.Common.Database.Player player = CreateDrawCompatibilityPlayer(uid);
            using LoopbackSessionHarness harness = new(
                CreateDrawCompatibilityCharacter(uid),
                player,
                CreateDrawCompatibilityInventory(uid, []),
                "mainline-last-pass");
            harness.Session.stage = CreateLoginAccountCompatibilityStage(uid);

            Dictionary<int, long> expectedLastPassStages = new();
            for (int index = 0; index < chapters.Count; index++)
            {
                MainLineChapterTable chapter = chapters[index];
                uint stageId = checked((uint)chapter.StageId.First(stageId => stageId > 0));
                (GuideGroupTable Guide, GuideCompleteTable Completion) openedGuide =
                    index == 0 ? matchingGuide : nonmatchingGuide;
                int guidePacketId = 88_205 + index;
                InvokeRegisteredRequestHandler(
                    nameof(GuideOpenRequest),
                    harness.Session,
                    guidePacketId,
                    new GuideCompleteRequest { GuideGroupId = openedGuide.Guide.Id });
                AssertEqual(0, ReadResponsePayload<GuideOpenResponse>(
                    harness,
                    guidePacketId,
                    nameof(GuideOpenResponse),
                    $"Mainline chapter {chapter.ChapterId} guide open").Code,
                    $"Mainline chapter {chapter.ChapterId} guide open Code");

                long fightId = 88_201 + index;
                int packetId = 88_210 + index;
                harness.Session.fight = new AscNet.GameServer.Game.Fight(
                    new PreFightRequest { PreFightData = new() { StageId = stageId } },
                    checked((uint)fightId));

                InvokeRegisteredRequestHandler(
                    nameof(FightSettleRequest),
                    harness.Session,
                    packetId,
                    CreateMissingStageSettleRequest(stageId, fightId, uid));
                FightSettleResponse response = (FightSettleResponse)ReadResponsePayload(
                    harness,
                    packetId,
                    nameof(FightSettleResponse),
                    $"Mainline chapter {chapter.ChapterId} settle",
                    typeof(FightSettleResponse),
                    maxPacketsToRead: 20);
                AssertEqual(0, response.Code, $"Mainline chapter {chapter.ChapterId} settle Code");
                AssertEqual((long)stageId,
                    player.FubenMainLineData.LastPassStage.GetValueOrDefault(chapter.ChapterId),
                    $"Mainline chapter {chapter.ChapterId} LastPassStage");
                expectedLastPassStages[chapter.ChapterId] = stageId;
                AssertNoAvailablePacket(harness, $"Mainline chapter {chapter.ChapterId} settle");
                if (index == 0)
                {
                    AssertEqual(true, player.PlayerData.GuideData.Contains(openedGuide.Guide.Id),
                        "Matching stage settlement completes opened server-driven guide");
                    AssertEqual(null, harness.Session.OpenedGuideGroupId,
                        "Matching stage settlement clears opened guide");
                }
                else
                {
                    AssertEqual(false, player.PlayerData.GuideData.Contains(openedGuide.Guide.Id),
                        "Nonmatching stage settlement preserves incomplete opened guide");
                    AssertEqual(openedGuide.Guide.Id, harness.Session.OpenedGuideGroupId,
                        "Nonmatching stage settlement keeps opened guide pending");
                }
            }

            uint courseStageId = checked((uint)nonmatchingGuide.Completion.Param[1]);
            harness.Session.fight = new AscNet.GameServer.Game.Fight(
                new PreFightRequest { PreFightData = new() { StageId = courseStageId } }, 88_220);
            InvokeRegisteredRequestHandler(nameof(FightSettleRequest), harness.Session, 88_221,
                CreateMissingStageSettleRequest(courseStageId, 88_220, uid));
            AssertEqual(0, ((FightSettleResponse)ReadResponsePayload(
                harness, 88_221, nameof(FightSettleResponse), "Course stage settle",
                typeof(FightSettleResponse), maxPacketsToRead: 20)).Code, "Course stage settle Code");
            AssertEqual(false, player.PlayerData.GuideData.Contains(nonmatchingGuide.Guide.Id),
                "Matching course stage settlement cannot replace the reward claim");
            AssertEqual(nonmatchingGuide.Guide.Id, harness.Session.OpenedGuideGroupId,
                "Unclaimed course guide remains pending");

            InvokeRegisteredRequestHandler(nameof(GetCourseRewardRequest), harness.Session, 88_222,
                new GetCourseRewardRequest { StageId = checked((int)courseStageId) });
            AssertEqual(0, ((GetCourseRewardResponse)ReadResponsePayload(
                harness, 88_222, nameof(GetCourseRewardResponse), "Course guide reward claim",
                typeof(GetCourseRewardResponse), maxPacketsToRead: 20)).Code, "Course guide claim Code");
            AssertEqual(nonmatchingGuide.Guide.Id, ReadPushPayload<NotifyGuide>(
                harness, nameof(NotifyGuide), "Course guide claim notification").GuideGroupId,
                "Course guide notification follows the claim response");
            AssertEqual(true, player.PlayerData.GuideData.Contains(nonmatchingGuide.Guide.Id),
                "Course reward claim completes the pending course guide");
            AssertEqual(null, harness.Session.OpenedGuideGroupId,
                "Course reward claim clears the pending guide");
            AssertEqual(true, harness.Session.stage.Course.Contains(courseStageId),
                "Course reward claim records claimed state");
            InvokeRegisteredRequestHandler(nameof(GetCourseRewardRequest), harness.Session, 88_223,
                new GetCourseRewardRequest { StageId = checked((int)courseStageId) });
            AssertEqual(20026014, ReadResponsePayload<GetCourseRewardResponse>(
                harness, 88_223, nameof(GetCourseRewardResponse), "Course guide claim retry").Code,
                "Course reward duplicate claim retains its error contract");
            AssertEqual(1, player.PlayerData.GuideData.Count(id => id == nonmatchingGuide.Guide.Id),
                "Course reward retry cannot duplicate guide completion");
            AssertNoAvailablePacket(harness, "Course guide claim retry");

            // A durable course claim can outlive a failed guide save.
            player.PlayerData.GuideData.Remove(nonmatchingGuide.Guide.Id);
            harness.Session.OpenedGuideGroupId = nonmatchingGuide.Guide.Id;
            guidePlayerSaves.ThrowOnReplaceOne = true;
            InvokeRegisteredRequestHandler(nameof(GetCourseRewardRequest), harness.Session, 88_224,
                new GetCourseRewardRequest { StageId = checked((int)courseStageId) });
            guidePlayerSaves.ThrowOnReplaceOne = false;
            AssertEqual(20026014, ReadResponsePayload<GetCourseRewardResponse>(
                harness, 88_224, nameof(GetCourseRewardResponse), "Course guide save failure").Code,
                "Course guide save failure retains already-claimed response");
            AssertEqual(false, player.PlayerData.GuideData.Contains(nonmatchingGuide.Guide.Id),
                "Failed course guide save rolls back completion");
            AssertNoAvailablePacket(harness, "Failed course guide save sends no completion");
            InvokeRegisteredRequestHandler(nameof(GetCourseRewardRequest), harness.Session, 88_225,
                new GetCourseRewardRequest { StageId = checked((int)courseStageId) });
            AssertEqual(20026014, ReadResponsePayload<GetCourseRewardResponse>(
                harness, 88_225, nameof(GetCourseRewardResponse), "Course guide recovered claim").Code,
                "Recovered guide does not regrant the course reward");
            AssertEqual(nonmatchingGuide.Guide.Id, ReadPushPayload<NotifyGuide>(
                harness, nameof(NotifyGuide), "Course guide recovered claim notification").GuideGroupId,
                "Persisted course claim retry notifies the waiting guide after response");
            AssertNoAvailablePacket(harness, "Recovered course guide claim");

            expectedLastPassStages[chapters[0].ChapterId] = courseStageId;

            AscNet.Common.Database.Player reload =
                MongoDB.Bson.Serialization.BsonSerializer.Deserialize<AscNet.Common.Database.Player>(player.ToBson());
            AssertEqual(true, reload.PlayerData.GuideData.Contains(nonmatchingGuide.Guide.Id),
                "Claimed course guide survives player reload");
            foreach ((int chapterId, long stageId) in expectedLastPassStages)
            {
                AssertEqual(stageId,
                    reload.FubenMainLineData.LastPassStage.GetValueOrDefault(chapterId),
                    $"Mainline chapter {chapterId} persisted LastPassStage");
            }
        }

        private static void ValidateRequestHandlerRegistration(string requestName)
        {
            Dictionary<string, RequestPacketHandlerDelegate> handlersSnapshot = new(PacketFactory.ReqHandlers);

            try
            {
                PacketFactory.ReqHandlers.Remove(requestName);
                PacketFactory.LoadPacketHandlers();

                RequestPacketHandlerDelegate? handler = PacketFactory.GetRequestPacketHandler(requestName);
                if (handler is null)
                    throw new InvalidDataException($"PacketFactory did not register {requestName}.");
            }
            finally
            {
                PacketFactory.ReqHandlers.Clear();
                foreach (KeyValuePair<string, RequestPacketHandlerDelegate> handler in handlersSnapshot)
                    PacketFactory.ReqHandlers.Add(handler.Key, handler.Value);
            }
        }

        private static MethodInfo GetRegisteredRequestHandlerMethod(string requestName)
        {
            Dictionary<string, RequestPacketHandlerDelegate> handlersSnapshot = new(PacketFactory.ReqHandlers);

            try
            {
                PacketFactory.ReqHandlers.Remove(requestName);
                PacketFactory.LoadPacketHandlers();

                RequestPacketHandlerDelegate? handler = PacketFactory.GetRequestPacketHandler(requestName);
                if (handler is null)
                    throw new InvalidDataException($"PacketFactory did not register {requestName}.");

                return handler.Method;
            }
            finally
            {
                PacketFactory.ReqHandlers.Clear();
                foreach (KeyValuePair<string, RequestPacketHandlerDelegate> handler in handlersSnapshot)
                    PacketFactory.ReqHandlers.Add(handler.Key, handler.Value);
            }
        }

        private static RequestPacketHandlerDelegate GetRegisteredRequestHandler(string requestName)
        {
            Dictionary<string, RequestPacketHandlerDelegate> handlersSnapshot = new(PacketFactory.ReqHandlers);

            try
            {
                PacketFactory.ReqHandlers.Remove(requestName);
                PacketFactory.LoadPacketHandlers();

                return PacketFactory.GetRequestPacketHandler(requestName)
                    ?? throw new InvalidDataException($"PacketFactory did not register {requestName}.");
            }
            finally
            {
                PacketFactory.ReqHandlers.Clear();
                foreach (KeyValuePair<string, RequestPacketHandlerDelegate> handler in handlersSnapshot)
                    PacketFactory.ReqHandlers.Add(handler.Key, handler.Value);
            }
        }

        private static void InvokeRegisteredRequestHandler(string requestName, Session session, int packetId, object? request)
        {
            RequestPacketHandlerDelegate handler = GetRegisteredRequestHandler(requestName);
            Packet.Request packet = new()
            {
                Id = packetId,
                Name = requestName,
                Content = request is null ? [] : MessagePackSerialize(request.GetType(), request)
            };

            try
            {
                handler.Invoke(session, packet);
            }
            catch (Exception exception)
            {
                throw new InvalidDataException($"{requestName}: registered handler invocation failed.", exception);
            }
        }

        private static TResponse ReadResponsePayload<TResponse>(
            LoopbackSessionHarness harness,
            int expectedPacketId,
            string expectedResponseName,
            string name,
            int maxPacketsToRead = 1)
        {
            return (TResponse)ReadResponsePayload(
                harness, expectedPacketId, expectedResponseName, name, typeof(TResponse), maxPacketsToRead);
        }

        private static object ReadResponsePayload(
            LoopbackSessionHarness harness,
            int expectedPacketId,
            string expectedResponseName,
            string name,
            Type responseType,
            int maxPacketsToRead = 1)
        {
            for (int packetIndex = 0; packetIndex < maxPacketsToRead; packetIndex++)
            {
                Packet packet = harness.ReadPacket(packetIndex == 0 ? name : $"{name} packet {packetIndex + 1}");
                if (packet.Type == Packet.ContentType.Push && maxPacketsToRead > 1)
                    continue;

                AssertEqual(Packet.ContentType.Response, packet.Type, $"{name} packet type");
                Packet.Response response = MessagePackSerializer.Deserialize<Packet.Response>(packet.Content);
                AssertEqual(expectedPacketId, response.Id, $"{name} packet id");
                AssertEqual(expectedResponseName, response.Name, $"{name} packet name");
                return MessagePackDeserialize(responseType, response.Content)
                    ?? throw new InvalidDataException($"{name}: {responseType.FullName} deserialized as nil.");
            }

            throw new InvalidDataException($"{name}: expected {expectedResponseName} response within {maxPacketsToRead} packets.");
        }


        private static TPush ReadPushPayload<TPush>(
            LoopbackSessionHarness harness, string expectedPushName, string name, int maxPacketsToRead = 1)
        {
            for (int packetIndex = 0; packetIndex < maxPacketsToRead; packetIndex++)
            {
                Packet packet = harness.ReadPacket(packetIndex == 0 ? name : $"{name} packet {packetIndex + 1}");
                AssertEqual(Packet.ContentType.Push, packet.Type, $"{name} packet type");
                Packet.Push push = MessagePackSerializer.Deserialize<Packet.Push>(packet.Content);
                if (maxPacketsToRead > 1 && push.Name == nameof(NotifyTask) && expectedPushName != nameof(NotifyTask))
                    continue;
                AssertEqual(expectedPushName, push.Name, $"{name} packet name");
                return MessagePackSerializer.Deserialize<TPush>(push.Content);
            }

            throw new InvalidDataException($"{name}: expected {expectedPushName} push within {maxPacketsToRead} packets.");
        }

        private static JObject ReadPushMapPayload(LoopbackSessionHarness harness, string expectedPushName, string name)
        {
            Packet packet = harness.ReadPacket(name);
            AssertEqual(Packet.ContentType.Push, packet.Type, $"{name} packet type");
            Packet.Push push = MessagePackSerializer.Deserialize<Packet.Push>(packet.Content);
            AssertEqual(expectedPushName, push.Name, $"{name} packet name");
            return JObject.Parse(MessagePackSerializer.ConvertToJson(push.Content));
        }

        private static JObject ReadResponseMapPayload(LoopbackSessionHarness harness, int expectedPacketId, string expectedResponseName, string name)
        {
            Packet packet = harness.ReadPacket(name);
            AssertEqual(Packet.ContentType.Response, packet.Type, $"{name} packet type");
            Packet.Response response = MessagePackSerializer.Deserialize<Packet.Response>(packet.Content);
            AssertEqual(expectedPacketId, response.Id, $"{name} packet id");
            AssertEqual(expectedResponseName, response.Name, $"{name} packet name");
            return JObject.Parse(MessagePackSerializer.ConvertToJson(response.Content));
        }

        private static MethodInfo RequiredMethod(Type declaringType, string name, BindingFlags bindingFlags)
        {
            return RequiredMethod(declaringType, name, bindingFlags, Type.EmptyTypes);
        }

        private static MethodInfo RequiredMethod(Type declaringType, string name, BindingFlags bindingFlags, Type[] parameterTypes)
        {
            return declaringType.GetMethod(name, bindingFlags, binder: null, types: parameterTypes, modifiers: null)
                ?? throw new MissingMethodException(declaringType.FullName, name);
        }

        private static MethodInfo RequiredGenericMethodDefinition(Type declaringType, string name, BindingFlags bindingFlags, int parameterCount)
        {
            MethodInfo[] matches = declaringType.GetMethods(bindingFlags)
                .Where(method => method.Name == name && method.IsGenericMethodDefinition && method.GetParameters().Length == parameterCount)
                .ToArray();

            return matches.Length switch
            {
                1 => matches[0],
                0 => throw new MissingMethodException(declaringType.FullName, name),
                _ => throw new AmbiguousMatchException($"{declaringType.FullName}.{name} has {matches.Length} generic overloads with {parameterCount} parameters.")
            };
        }

        private static Type RequiredAscNetGameServerType(string fullName)
        {
            return typeof(PacketFactory).Assembly.GetType(fullName, throwOnError: true)
                ?? throw new TypeLoadException(fullName);
        }

        private static void AssertMethodTransitivelyCalls(MethodInfo method, MethodInfo target, string name)
        {
            if (!CallsTargetTransitively(method, target, []))
                throw new InvalidDataException($"{name}: expected {method.DeclaringType?.FullName}.{method.Name} to call {target.DeclaringType?.FullName}.{target.Name} directly or through a private helper.");
        }

        private static void AssertMethodDoesNotTransitivelyCall(MethodInfo method, MethodInfo target, string name)
        {
            if (CallsTargetTransitively(method, target, []))
                throw new InvalidDataException($"{name}: expected {method.DeclaringType?.FullName}.{method.Name} not to call {target.DeclaringType?.FullName}.{target.Name} directly or through a private helper.");
        }

        private static void AssertMethodTransitivelyCallsGenericMethod(MethodInfo method, MethodInfo genericMethodDefinition, Type genericArgument, string name)
        {
            if (!CallsGenericTargetTransitively(method, genericMethodDefinition, genericArgument, []))
                throw new InvalidDataException($"{name}: expected {method.DeclaringType?.FullName}.{method.Name} to call {FormatGenericMethod(genericMethodDefinition, genericArgument)} directly or through a private helper.");
        }

        private static void AssertMethodDoesNotTransitivelyCallGenericMethod(MethodInfo method, MethodInfo genericMethodDefinition, Type genericArgument, string name)
        {
            if (CallsGenericTargetTransitively(method, genericMethodDefinition, genericArgument, []))
                throw new InvalidDataException($"{name}: expected {method.DeclaringType?.FullName}.{method.Name} not to call {FormatGenericMethod(genericMethodDefinition, genericArgument)} directly or through a private helper.");
        }

        private static bool CallsGenericTargetTransitively(MethodInfo method, MethodInfo genericMethodDefinition, Type genericArgument, HashSet<string> visited)
        {
            if (!visited.Add(MethodKey(method)))
                return false;

            foreach (MethodBase calledMethod in CalledMethods(method))
            {
                if (GenericMethodsMatch(calledMethod, genericMethodDefinition, genericArgument))
                    return true;

                if (calledMethod is MethodInfo nestedMethod && CanTraversePrivateHelper(method, nestedMethod) && CallsGenericTargetTransitively(nestedMethod, genericMethodDefinition, genericArgument, visited))
                    return true;
            }

            return false;
        }

        private static bool CallsTargetTransitively(MethodInfo method, MethodInfo target, HashSet<string> visited)
        {
            if (method.GetMethodBody() is null || !visited.Add(MethodKey(method)))
                return false;

            foreach (MethodBase calledMethod in CalledMethods(method))
            {
                if (MethodsMatch(calledMethod, target))
                    return true;

                if (calledMethod is MethodInfo nestedMethod && CanTraversePrivateHelper(method, nestedMethod) && CallsTargetTransitively(nestedMethod, target, visited))
                    return true;
            }

            return false;
        }

        private static bool CanTraversePrivateHelper(MethodInfo method, MethodInfo candidate)
        {
            Type? methodType = method.DeclaringType;
            Type? candidateType = candidate.DeclaringType;
            if (methodType is null || candidateType is null)
                return false;

            bool sameTypeHelper = candidateType == methodType;
            bool generatedClosureHelper = candidateType.DeclaringType == methodType
                || methodType.DeclaringType == candidateType
                || (methodType.DeclaringType is not null && methodType.DeclaringType == candidateType.DeclaringType);
            return sameTypeHelper
                ? candidate.IsPrivate
                : generatedClosureHelper && !candidate.IsPublic;
        }

        private static void AssertCallResultFeedsConditionalBranch(MethodInfo method, MethodInfo target, string name)
        {
            byte[] il = method.GetMethodBody()?.GetILAsByteArray()
                ?? throw new InvalidDataException($"{method.DeclaringType?.FullName}.{method.Name}: method body is unavailable.");
            Module module = method.Module;
            Type[] typeArguments = method.DeclaringType?.GetGenericArguments() ?? Type.EmptyTypes;
            Type[] methodArguments = method.GetGenericArguments();

            for (int offset = 0; offset < il.Length;)
            {
                OpCode opCode = ReadOpCode(il, ref offset);
                if (opCode.OperandType == OperandType.InlineMethod)
                {
                    int metadataToken = BitConverter.ToInt32(il, offset);
                    offset += 4;

                    MethodBase? calledMethod;
                    try
                    {
                        calledMethod = module.ResolveMethod(metadataToken, typeArguments, methodArguments);
                    }
                    catch (ArgumentException)
                    {
                        continue;
                    }

                    if (calledMethod is not null && MethodsMatch(calledMethod, target))
                    {
                        if (NextMeaningfulOpCodeIsConditionalBranch(il, offset))
                            return;

                        throw new InvalidDataException($"{name}: expected {method.DeclaringType?.FullName}.{method.Name} to branch on {target.DeclaringType?.FullName}.{target.Name}'s return value.");
                    }
                }
                else
                {
                    offset += OperandSize(opCode.OperandType, il, offset);
                }
            }

            throw new InvalidDataException($"{name}: expected {method.DeclaringType?.FullName}.{method.Name} to call {target.DeclaringType?.FullName}.{target.Name}.");
        }
        private static void AssertSessionCharacterEquipsFeedsCall(MethodInfo method, MethodInfo consumer, MethodInfo sessionCharacterGetter, MethodInfo characterEquipsGetter, string name)
        {
            List<IlInstruction> instructions = ReadIlInstructions(method).ToList();
            int consumerIndex = FindCallIndex(instructions, consumer, startIndex: 0);
            if (consumerIndex < 0)
                throw new InvalidDataException($"{name}: expected {method.DeclaringType?.FullName}.{method.Name} to call {consumer.DeclaringType?.FullName}.{consumer.Name}.");

            AssertRecentSessionCharacterEquipsSource(instructions, consumerIndex, sessionCharacterGetter, characterEquipsGetter, name);
        }

        private static void AssertRecentSessionCharacterEquipsSource(List<IlInstruction> instructions, int consumerIndex, MethodInfo sessionCharacterGetter, MethodInfo characterEquipsGetter, string name)
        {
            int equipsGetterIndex = -1;
            int firstGetterCandidate = Math.Max(0, consumerIndex - 24);
            for (int index = consumerIndex - 1; index >= firstGetterCandidate; index--)
            {
                if (instructions[index].Operand is MethodBase calledMethod && MethodsMatch(calledMethod, characterEquipsGetter))
                {
                    equipsGetterIndex = index;
                    break;
                }
            }

            if (equipsGetterIndex < 0)
                throw new InvalidDataException($"{name}: expected the consumed equip list to come from Character.Equips.");

            int firstCharacterCandidate = Math.Max(0, equipsGetterIndex - 8);
            for (int index = equipsGetterIndex - 1; index >= firstCharacterCandidate; index--)
            {
                if (instructions[index].Operand is MethodBase calledMethod && MethodsMatch(calledMethod, sessionCharacterGetter))
                    return;
            }

            throw new InvalidDataException($"{name}: expected Character.Equips to be loaded from Session.character.");
        }

        private static void AssertCallPrecedes(MethodInfo method, MethodInfo firstTarget, MethodInfo secondTarget, string name)
        {
            List<IlInstruction> instructions = ReadIlInstructions(method).ToList();
            int firstIndex = FindCallIndex(instructions, firstTarget, startIndex: 0);
            if (firstIndex < 0)
                throw new InvalidDataException($"{name}: expected {method.DeclaringType?.FullName}.{method.Name} to call {firstTarget.DeclaringType?.FullName}.{firstTarget.Name}.");

            int secondIndex = FindCallIndex(instructions, secondTarget, startIndex: firstIndex + 1);
            if (secondIndex < 0)
                throw new InvalidDataException($"{name}: expected {method.DeclaringType?.FullName}.{method.Name} to call {secondTarget.DeclaringType?.FullName}.{secondTarget.Name} after {firstTarget.DeclaringType?.FullName}.{firstTarget.Name}.");

            int firstReturnIndex = instructions.FindIndex(instruction => instruction.OpCode.FlowControl == FlowControl.Return);
            if (firstReturnIndex >= 0 && firstReturnIndex < firstIndex)
                throw new InvalidDataException($"{name}: expected {firstTarget.DeclaringType?.FullName}.{firstTarget.Name} before the first return.");
        }

        private static void AssertCallIsConditionallyGuarded(MethodInfo method, MethodInfo target, string name)
        {
            List<IlInstruction> instructions = ReadIlInstructions(method).ToList();
            int callIndex = FindCallIndex(instructions, target, startIndex: 0);
            if (callIndex < 0)
                throw new InvalidDataException($"{name}: expected {method.DeclaringType?.FullName}.{method.Name} to call {target.DeclaringType?.FullName}.{target.Name}.");
            if (!HasConditionalBranchGuard(instructions, callIndex, callIndex))
                throw new InvalidDataException($"{name}: expected {target.DeclaringType?.FullName}.{target.Name} to be reached through a conditional branch.");
        }



        private static void AssertEquipDataPayloadEquals(EquipData expected, EquipData actual, string name)
        {
            AssertEqual(expected.Id, actual.Id, $"{name} instance id");
            AssertEqual(expected.TemplateId, actual.TemplateId, $"{name} template id");
            AssertEqual(expected.CharacterId, actual.CharacterId, $"{name} character id");
            AssertEqual(expected.Level, actual.Level, $"{name} level");
            AssertEqual(expected.Exp, actual.Exp, $"{name} exp");
            AssertEqual(expected.Breakthrough, actual.Breakthrough, $"{name} breakthrough");
            AssertEqual(expected.IsLock, actual.IsLock, $"{name} lock state");
            AssertEqual(expected.CreateTime, actual.CreateTime, $"{name} create time");
            AssertEqual(expected.IsRecycle, actual.IsRecycle, $"{name} recycle state");
            if (actual.ResonanceInfo is null)
                throw new InvalidDataException($"{name}: expected ResonanceInfo to round-trip as a list.");
            if (actual.UnconfirmedResonanceInfo is null)
                throw new InvalidDataException($"{name}: expected UnconfirmedResonanceInfo to round-trip as a list.");
            if (actual.AwakeSlotList is null)
                throw new InvalidDataException($"{name}: expected AwakeSlotList to round-trip as a list.");
            if (actual.WeaponOverrunData is null)
                throw new InvalidDataException($"{name}: expected WeaponOverrunData to round-trip as an object.");
            AssertEqual(expected.ResonanceInfo.Count, actual.ResonanceInfo.Count, $"{name} resonance count");
            AssertEqual(expected.UnconfirmedResonanceInfo.Count, actual.UnconfirmedResonanceInfo.Count, $"{name} unconfirmed resonance count");
            AssertEqual(expected.AwakeSlotList.Count, actual.AwakeSlotList.Count, $"{name} awake slot count");
            AssertEqual(expected.WeaponOverrunData.Level, actual.WeaponOverrunData.Level, $"{name} weapon overrun level");
            AssertEqual(expected.WeaponOverrunData.ChoseSuit, actual.WeaponOverrunData.ChoseSuit, $"{name} weapon overrun chose suit");
            AssertEqual(expected.WeaponOverrunData.ActiveSuits.Count, actual.WeaponOverrunData.ActiveSuits.Count, $"{name} weapon overrun active suit count");
        }

        private static object CreateEquipOneKeyFeedOperationInfos(Type requestType)
        {
            MemberInfo operationInfosMember = RequiredDataMember(requestType, "OperationInfos");
            Type operationInfosType = MemberValueType(operationInfosMember);
            System.Collections.IList operationInfos = CreateListInstance(operationInfosType, "EquipOneKeyFeedRequest.OperationInfos");
            Type operationInfoType = RequiredListElementType(operationInfosType, "EquipOneKeyFeedRequest.OperationInfos");

            object itemOperation = Activator.CreateInstance(operationInfoType)
                ?? throw new InvalidDataException("EquipOneKeyFeedRequest.OperationInfos item: expected a public parameterless constructor for MessagePack.");
            SetRequiredMemberValue(itemOperation, "UseEquipIdList", null);
            SetRequiredIntegerList(itemOperation, "UseItemIdList", [3001, 3002]);
            SetRequiredIntegerMember(itemOperation, "OperationType", 1);
            SetRequiredIntegerList(itemOperation, "UseItemCountList", [2, 3]);
            operationInfos.Add(itemOperation);

            object equipOperation = Activator.CreateInstance(operationInfoType)
                ?? throw new InvalidDataException("EquipOneKeyFeedRequest.OperationInfos item: expected a public parameterless constructor for MessagePack.");
            SetRequiredIntegerList(equipOperation, "UseEquipIdList", [9101, 9102]);
            SetRequiredMemberValue(equipOperation, "UseItemIdList", null);
            SetRequiredIntegerMember(equipOperation, "OperationType", 2);
            SetRequiredMemberValue(equipOperation, "UseItemCountList", null);
            operationInfos.Add(equipOperation);

            return operationInfos;
        }

        private static void AssertEquipOneKeyFeedOperationInfos(object request)
        {
            object? operationInfosValue = GetRequiredMemberValue(request, "OperationInfos");
            if (operationInfosValue is not System.Collections.IList operationInfos)
                throw new InvalidDataException("EquipOneKeyFeedRequest.OperationInfos MessagePack round-trip: expected a list.");
            AssertEqual(2, operationInfos.Count, "EquipOneKeyFeedRequest.OperationInfos MessagePack round-trip count");

            object itemOperation = operationInfos[0]
                ?? throw new InvalidDataException("EquipOneKeyFeedRequest.OperationInfos[0] MessagePack round-trip: expected operation data.");
            AssertRequiredMemberNull(itemOperation, "UseEquipIdList", "EquipOneKeyFeedRequest.OperationInfos[0].UseEquipIdList nullable MessagePack round-trip");
            AssertIntegerList([3001, 3002], GetRequiredIntegerList(itemOperation, "UseItemIdList"), "EquipOneKeyFeedRequest.OperationInfos[0].UseItemIdList MessagePack round-trip");
            AssertEqual(1, GetRequiredIntegerMember(itemOperation, "OperationType"), "EquipOneKeyFeedRequest.OperationInfos[0].OperationType MessagePack round-trip");
            AssertIntegerList([2, 3], GetRequiredIntegerList(itemOperation, "UseItemCountList"), "EquipOneKeyFeedRequest.OperationInfos[0].UseItemCountList MessagePack round-trip");

            object equipOperation = operationInfos[1]
                ?? throw new InvalidDataException("EquipOneKeyFeedRequest.OperationInfos[1] MessagePack round-trip: expected operation data.");
            AssertIntegerList([9101, 9102], GetRequiredIntegerList(equipOperation, "UseEquipIdList"), "EquipOneKeyFeedRequest.OperationInfos[1].UseEquipIdList MessagePack round-trip");
            AssertRequiredMemberNull(equipOperation, "UseItemIdList", "EquipOneKeyFeedRequest.OperationInfos[1].UseItemIdList nullable MessagePack round-trip");
            AssertEqual(2, GetRequiredIntegerMember(equipOperation, "OperationType"), "EquipOneKeyFeedRequest.OperationInfos[1].OperationType MessagePack round-trip");
            AssertRequiredMemberNull(equipOperation, "UseItemCountList", "EquipOneKeyFeedRequest.OperationInfos[1].UseItemCountList nullable MessagePack round-trip");
        }

        private static void ValidateEquipPutOnSlotSwapBehavior(IReadOnlyList<EquipTable> currentEquipRows)
        {
            Type equipModuleType = RequiredAscNetGameServerType("AscNet.GameServer.Handlers.EquipModule");
            MethodInfo isSameEquipSlot = RequiredMethod(
                equipModuleType,
                "IsSameEquipSlot",
                BindingFlags.Static | BindingFlags.NonPublic,
                [typeof(EquipTable), typeof(EquipTable)]);
            MethodInfo equipPutOnHandler = GetRegisteredRequestHandlerMethod("EquipPutOnRequest");
            MethodInfo sendPush = RequiredGenericMethodDefinition(
                typeof(Session),
                nameof(Session.SendPush),
                BindingFlags.Instance | BindingFlags.Public,
                parameterCount: 1);
            MethodInfo equipDataListAddRange = RequiredMethod(
                typeof(List<EquipData>),
                nameof(List<EquipData>.AddRange),
                BindingFlags.Instance | BindingFlags.Public,
                [typeof(IEnumerable<EquipData>)]);

            AssertMethodTransitivelyCalls(equipPutOnHandler, isSameEquipSlot, "EquipPutOnRequestHandler target-table slot comparison helper");
            AssertMethodTransitivelyCallsGenericMethod(equipPutOnHandler, sendPush, typeof(NotifyEquipDataList), "EquipPutOnRequestHandler equip swap notification push");
            AssertMethodTransitivelyCalls(equipPutOnHandler, equipDataListAddRange, "EquipPutOnRequestHandler notifies all previous equips unequipped from the occupied slot");

            EquipTable[] weaponSlotRows = currentEquipRows
                .Where(equip => AscNet.Common.Database.Character.IsOwnableEquipTemplate(equip) && equip.Type == 1)
                .Take(2)
                .ToArray();
            if (weaponSlotRows.Length < 2)
                throw new InvalidDataException("EquipPutOnRequestHandler slot swap behavior: expected at least two current-client Type 1 weapon rows.");

            AssertEqual(
                true,
                InvokeIsSameEquipSlot(isSameEquipSlot, weaponSlotRows[0], weaponSlotRows[1], "EquipPutOnRequestHandler Type 1 weapon slot helper"),
                "EquipPutOnRequestHandler Type 1 weapons share a slot");

            (EquipTable memoryTarget, EquipTable memorySameSite, EquipTable memoryDifferentSite) = SelectMemorySlotRows(currentEquipRows);
            AssertEqual(
                true,
                InvokeIsSameEquipSlot(isSameEquipSlot, memorySameSite, memoryTarget, "EquipPutOnRequestHandler memory same-site slot helper"),
                "EquipPutOnRequestHandler memory rows with same Type and Site share a slot");
            AssertEqual(
                false,
                InvokeIsSameEquipSlot(isSameEquipSlot, memoryDifferentSite, memoryTarget, "EquipPutOnRequestHandler memory different-site slot helper"),
                "EquipPutOnRequestHandler memory rows with same Type and different Site do not share a slot");

            AssertEquipPutOnUnequipsEveryExistingWeaponAndNotifies(equipPutOnHandler, currentEquipRows);
            AssertEquipPutOnValidationAndLockPersistence(currentEquipRows);
        }

        private static (EquipTable Target, EquipTable SameSite, EquipTable DifferentSite) SelectMemorySlotRows(IReadOnlyList<EquipTable> currentEquipRows)
        {
            foreach (IGrouping<int, EquipTable> typeGroup in currentEquipRows
                .Where(equip => AscNet.Common.Database.Character.IsOwnableEquipTemplate(equip) && equip.Type is not 1 and not 99)
                .GroupBy(equip => equip.Type))
            {
                IGrouping<int, EquipTable>? sameSiteGroup = typeGroup
                    .GroupBy(equip => equip.Site)
                    .FirstOrDefault(siteGroup => siteGroup.Count() >= 2);
                if (sameSiteGroup is null)
                    continue;

                EquipTable? differentSite = typeGroup.FirstOrDefault(equip => equip.Site != sameSiteGroup.Key);
                if (differentSite is null)
                    continue;

                EquipTable[] sameSiteRows = sameSiteGroup.Take(2).ToArray();
                return (sameSiteRows[0], sameSiteRows[1], differentSite);
            }

            throw new InvalidDataException("EquipPutOnRequestHandler slot swap behavior: expected current-client memory equip rows with a same Type/Site pair and a same-Type different-Site row.");
        }

        private static bool InvokeIsSameEquipSlot(MethodInfo isSameEquipSlot, EquipTable? equippedTable, EquipTable targetTable, string name)
        {
            return (bool)(isSameEquipSlot.Invoke(null, [equippedTable, targetTable])
                ?? throw new InvalidDataException($"{name}: IsSameEquipSlot returned nil."));
        }

        private static void AssertEquipPutOnUnequipsEveryExistingWeaponAndNotifies(MethodInfo equipPutOnHandler, IReadOnlyList<EquipTable> currentEquipRows)
        {
            List<EquipTable> weaponRows = currentEquipRows
                .Where(equip => AscNet.Common.Database.Character.IsOwnableEquipTemplate(equip) && equip.Type == 1)
                .ToList();
            if (weaponRows.Count < 3)
                throw new InvalidDataException("EquipPutOnRequestHandler behavior: expected at least three current-client Type 1 weapon rows.");
            EquipTable targetWeapon = weaponRows[0];
            EquipTable firstPreviousWeapon = weaponRows.First(weapon => weapon.Id != targetWeapon.Id);
            EquipTable secondPreviousWeapon = weaponRows.First(weapon => weapon.Id != targetWeapon.Id && weapon.Id != firstPreviousWeapon.Id);
            CharacterTable targetCharacterRow = TableReaderV2.Parse<CharacterTable>()
                .FirstOrDefault(character => character.EquipType == targetWeapon.Type
                    && (targetWeapon.CharacterId == 0 || targetWeapon.CharacterId == character.Id))
                ?? throw new InvalidDataException("EquipPutOnRequestHandler behavior: expected a character compatible with the selected weapon.");
            int characterId = targetCharacterRow.Id;
            int requestSite = targetWeapon.Site;
            EquipData firstPreviousEquip = CreateEquipPutOnTestEquip(92001, firstPreviousWeapon, characterId);
            EquipData secondPreviousEquip = CreateEquipPutOnTestEquip(92002, secondPreviousWeapon, characterId);
            EquipData targetEquip = CreateEquipPutOnTestEquip(92003, targetWeapon, characterId: 0);
            EquipData otherCharacterWeapon = CreateEquipPutOnTestEquip(92004, secondPreviousWeapon, characterId + 1);

            AscNet.Common.Database.Character character = new()
            {
                Uid = 92000,
                Characters = [new CharacterData { Id = (uint)characterId }],
                Equips = [firstPreviousEquip, secondPreviousEquip, targetEquip, otherCharacterWeapon],
                Fashions = []
            };

            using MongoCollectionOverride mongoOverride =
                MongoCollectionOverride.InstallForDailySignInCompatibility(
                    out _,
                    out RecordingMongoCollectionProxy<AscNet.Common.Database.Character> characterCollection,
                    out _);

            using LoopbackSessionHarness harness = new(character);

            EquipPutOnRequest request = new()
            {
                CharacterId = characterId,
                EquipId = (int)targetEquip.Id,
                Site = requestSite
            };
            Packet.Request packet = new()
            {
                Id = 920,
                Name = nameof(EquipPutOnRequest),
                Content = MessagePackSerializer.Serialize(request)
            };

            try
            {
                equipPutOnHandler.Invoke(null, [harness.Session, packet]);
            }
            catch (TargetInvocationException exception) when (exception.InnerException is not null)
            {
                throw new InvalidDataException("EquipPutOnRequestHandler behavior: handler invocation failed.", exception.InnerException);
            }

            AssertEqual(characterId, targetEquip.CharacterId, "EquipPutOnRequestHandler behavior equipped requested Type 1 weapon");
            AssertEqual(0, firstPreviousEquip.CharacterId, "EquipPutOnRequestHandler behavior unequipped first previous Type 1 weapon");
            AssertEqual(0, secondPreviousEquip.CharacterId, "EquipPutOnRequestHandler behavior unequipped second previous Type 1 weapon");
            AssertEqual(characterId + 1, otherCharacterWeapon.CharacterId, "EquipPutOnRequestHandler behavior does not unequip another character's Type 1 weapon");
            AssertEqual(1, characterCollection.ReplaceOneCalls,
                "EquipPutOnRequestHandler persists equipment assignments");
            AssertEqual(characterId,
                characterCollection.LastReplacement?.Equips.Single(equip => equip.Id == targetEquip.Id).CharacterId ?? 0,
                "EquipPutOnRequestHandler persisted target assignment");


            Dictionary<uint, EquipTable> tableById = currentEquipRows.ToDictionary(equip => (uint)equip.Id);
            int remainingWeaponCount = character.Equips.Count(equip =>
                equip.CharacterId == characterId
                && tableById.TryGetValue(equip.TemplateId, out EquipTable? equipTable)
                && equipTable.Type == 1);
            AssertEqual(1, remainingWeaponCount, "EquipPutOnRequestHandler behavior character retains exactly one Type 1 weapon");

            Packet pushPacket = harness.ReadPacket("EquipPutOnRequestHandler NotifyEquipDataList push");
            AssertEqual(Packet.ContentType.Push, pushPacket.Type, "EquipPutOnRequestHandler first packet type");
            Packet.Push push = MessagePackSerializer.Deserialize<Packet.Push>(pushPacket.Content);
            AssertEqual(nameof(NotifyEquipDataList), push.Name, "EquipPutOnRequestHandler pushed equip data list");
            NotifyEquipDataList notifyEquipDataList = MessagePackSerializer.Deserialize<NotifyEquipDataList>(push.Content);
            AssertIntegerList(
                [firstPreviousEquip.Id, secondPreviousEquip.Id, targetEquip.Id],
                notifyEquipDataList.EquipDataList.Select(equip => (long)equip.Id).ToArray(),
                "EquipPutOnRequestHandler sends the complete affected slot");
            AssertIntegerList(
                [0, 0, characterId],
                notifyEquipDataList.EquipDataList.Select(equip => (long)equip.CharacterId).ToArray(),
                "EquipPutOnRequestHandler clears displaced weapons before assigning the replacement");

            Packet responsePacket = harness.ReadPacket("EquipPutOnRequestHandler response");
            AssertEqual(Packet.ContentType.Response, responsePacket.Type, "EquipPutOnRequestHandler second packet type");
            Packet.Response response = MessagePackSerializer.Deserialize<Packet.Response>(responsePacket.Content);
            AssertEqual(nameof(EquipPutOnResponse), response.Name, "EquipPutOnRequestHandler response packet name");
            EquipPutOnResponse equipPutOnResponse = MessagePackSerializer.Deserialize<EquipPutOnResponse>(response.Content);
            AssertEqual(0, equipPutOnResponse.Code, "EquipPutOnRequestHandler successful weapon swap response");

        }

        private static void AssertEquipPutOnValidationAndLockPersistence(IReadOnlyList<EquipTable> currentEquipRows)
        {
            CharacterTable[] characterRows = TableReaderV2.Parse<CharacterTable>().ToArray();
            (EquipTable targetTable, CharacterTable targetCharacter) = (
                from equip in currentEquipRows
                where AscNet.Common.Database.Character.IsOwnableEquipTemplate(equip)
                from characterRow in characterRows
                where characterRow.EquipType == equip.Type
                    && (equip.CharacterId == 0 || equip.CharacterId == characterRow.Id)
                select (equip, characterRow)).FirstOrDefault();
            if (targetTable is null || targetCharacter is null)
                throw new InvalidDataException("Equip request validation: expected a compatible equipment and character table pair.");
            EquipTable incompatibleTable = currentEquipRows.FirstOrDefault(equip =>
                AscNet.Common.Database.Character.IsOwnableEquipTemplate(equip)
                && equip.Site == 0
                && equip.Type != targetCharacter.EquipType)
                ?? throw new InvalidDataException("Equip request validation: expected an incompatible weapon table row.");
            EquipTable memoryTable = currentEquipRows.FirstOrDefault(equip =>
                AscNet.Common.Database.Character.IsOwnableEquipTemplate(equip)
                && equip.Type == 0
                && equip.Site is >= 1 and <= 6
                && equip.CharacterType == targetCharacter.Type)
                ?? throw new InvalidDataException("Equip request validation: expected a compatible Memory table row.");
            CharacterTable unownedCharacter = characterRows.FirstOrDefault(character => character.Id != targetCharacter.Id)
                ?? throw new InvalidDataException("Equip request validation: expected a second character table row.");

            EquipData targetEquip = CreateEquipPutOnTestEquip(93001, targetTable, characterId: 0);
            EquipData incompatibleEquip = CreateEquipPutOnTestEquip(93002, incompatibleTable, characterId: 0);
            EquipData memoryEquip = CreateEquipPutOnTestEquip(93003, memoryTable, characterId: 0);
            AscNet.Common.Database.Character character = new()
            {
                Uid = 93000,
                Characters = [new CharacterData { Id = (uint)targetCharacter.Id }],
                Equips = [targetEquip, incompatibleEquip, memoryEquip],
                Fashions = []
            };
            using MongoCollectionOverride mongoOverride =
                MongoCollectionOverride.InstallForDailySignInCompatibility(
                    out _,
                    out RecordingMongoCollectionProxy<AscNet.Common.Database.Character> characterCollection,
                    out _);
            using LoopbackSessionHarness harness = new(character);

            InvokeRegisteredRequestHandler(nameof(EquipUpdateLockRequest), harness.Session, 930,
                new EquipUpdateLockRequest { EquipId = (int)targetEquip.Id, IsLock = true });
            AssertEqual(0, ReadResponsePayload<EquipUpdateLockResponse>(
                harness, 930, nameof(EquipUpdateLockResponse), "EquipUpdateLock lock response").Code,
                "EquipUpdateLock lock succeeds");
            AssertEqual(1, characterCollection.ReplaceOneCalls, "EquipUpdateLock changed state saves Character");
            AscNet.Common.Database.Character reloaded = MongoDB.Bson.Serialization.BsonSerializer.Deserialize<AscNet.Common.Database.Character>(
                characterCollection.LastReplacement!.ToBson());
            AssertEqual(true, reloaded.Equips.Single(equip => equip.Id == targetEquip.Id).IsLock,
                "EquipUpdateLock persists through BSON reload");
            harness.Session.character = reloaded;
            targetEquip = reloaded.Equips.Single(equip => equip.Id == targetEquip.Id);
            incompatibleEquip = reloaded.Equips.Single(equip => equip.Id == incompatibleEquip.Id);
            memoryEquip = reloaded.Equips.Single(equip => equip.Id == memoryEquip.Id);

            InvokeRegisteredRequestHandler(nameof(EquipUpdateLockRequest), harness.Session, 931,
                new EquipUpdateLockRequest { EquipId = (int)targetEquip.Id, IsLock = true });
            AssertEqual(0, ReadResponsePayload<EquipUpdateLockResponse>(
                harness, 931, nameof(EquipUpdateLockResponse), "EquipUpdateLock unchanged response").Code,
                "EquipUpdateLock unchanged succeeds");
            AssertEqual(1, characterCollection.ReplaceOneCalls, "EquipUpdateLock unchanged state avoids save");

            InvokeRegisteredRequestHandler(nameof(EquipPutOnRequest), harness.Session, 932,
                new EquipPutOnRequest { EquipId = (int)targetEquip.Id, CharacterId = unownedCharacter.Id, Site = targetTable.Site });
            AssertEqual(20021012, ReadResponsePayload<EquipPutOnResponse>(
                harness, 932, nameof(EquipPutOnResponse), "EquipPutOn unowned character response").Code,
                "EquipPutOn rejects an unowned character");
            AssertEqual(0, targetEquip.CharacterId, "EquipPutOn unowned character preserves target assignment");
            AssertEqual(0, incompatibleEquip.CharacterId, "EquipPutOn unowned character preserves other assignments");
            AssertEqual(1, characterCollection.ReplaceOneCalls, "EquipPutOn unowned character avoids save");
            if (harness.TryReadAvailablePacket("EquipPutOn unowned character unexpected push", out Packet unownedUnexpected))
                throw new InvalidDataException($"EquipPutOn unowned character emitted unexpected {unownedUnexpected.Type} packet.");

            InvokeRegisteredRequestHandler(nameof(EquipPutOnRequest), harness.Session, 933,
                new EquipPutOnRequest { EquipId = (int)incompatibleEquip.Id, CharacterId = targetCharacter.Id, Site = incompatibleTable.Site });
            AssertEqual(20021012, ReadResponsePayload<EquipPutOnResponse>(
                harness, 933, nameof(EquipPutOnResponse), "EquipPutOn incompatible equipment response").Code,
                "EquipPutOn rejects incompatible equipment");
            AssertEqual(0, targetEquip.CharacterId, "EquipPutOn incompatible equipment preserves target assignment");
            AssertEqual(0, incompatibleEquip.CharacterId, "EquipPutOn incompatible equipment preserves assignment");
            AssertEqual(1, characterCollection.ReplaceOneCalls, "EquipPutOn incompatible equipment avoids save");
            if (harness.TryReadAvailablePacket("EquipPutOn incompatible equipment unexpected push", out Packet incompatibleUnexpected))
                throw new InvalidDataException($"EquipPutOn incompatible equipment emitted unexpected {incompatibleUnexpected.Type} packet.");

            InvokeRegisteredRequestHandler(nameof(EquipPutOnRequest), harness.Session, 934,
                new EquipPutOnRequest { EquipId = (int)targetEquip.Id, CharacterId = targetCharacter.Id, Site = targetTable.Site });
            Packet validEquipPacket = harness.ReadPacket("EquipPutOn valid equipment push");
            AssertEqual(Packet.ContentType.Push, validEquipPacket.Type, "EquipPutOn valid equipment push packet type");
            Packet.Push validEquipPush = MessagePackSerializer.Deserialize<Packet.Push>(validEquipPacket.Content);
            AssertEqual(nameof(NotifyEquipDataList), validEquipPush.Name, "EquipPutOn valid equipment push name");

            AssertEqual(0, ReadResponsePayload<EquipPutOnResponse>(
                harness, 934, nameof(EquipPutOnResponse), "EquipPutOn valid response").Code,
                "EquipPutOn valid equipment succeeds");
            AssertEqual(targetCharacter.Id, targetEquip.CharacterId, "EquipPutOn valid equipment assigns character");
            AssertEqual(2, characterCollection.ReplaceOneCalls, "EquipPutOn valid equipment saves Character");

            InvokeRegisteredRequestHandler(nameof(EquipPutOnRequest), harness.Session, 935,
                new EquipPutOnRequest { EquipId = (int)memoryEquip.Id, CharacterId = targetCharacter.Id, Site = memoryTable.Site });
            Packet memoryEquipPacket = harness.ReadPacket("EquipPutOn valid Memory push");
            AssertEqual(Packet.ContentType.Push, memoryEquipPacket.Type, "EquipPutOn valid Memory push packet type");
            Packet.Push memoryEquipPush = MessagePackSerializer.Deserialize<Packet.Push>(memoryEquipPacket.Content);
            AssertEqual(nameof(NotifyEquipDataList), memoryEquipPush.Name, "EquipPutOn valid Memory push name");

            AssertEqual(0, ReadResponsePayload<EquipPutOnResponse>(
                harness, 935, nameof(EquipPutOnResponse), "EquipPutOn valid Memory response").Code,
                "EquipPutOn valid Memory succeeds");
            AssertEqual(targetCharacter.Id, memoryEquip.CharacterId, "EquipPutOn valid Memory assigns character");
            AssertEqual(3, characterCollection.ReplaceOneCalls, "EquipPutOn valid Memory saves Character");
        }

        private static EquipData CreateEquipPutOnTestEquip(uint id, EquipTable table, int characterId)
        {
            return new EquipData
            {
                Id = id,
                TemplateId = (uint)table.Id,
                CharacterId = characterId,
                Level = 1,
                Exp = 0,
                Breakthrough = 0,
                ResonanceInfo = [],
                UnconfirmedResonanceInfo = [],
                AwakeSlotList = [],
                IsLock = false,
                IsRecycle = false
            };
        }

        private sealed class LoopbackSessionHarness : IDisposable
        {
            private static readonly MessagePackSerializerOptions PacketSerializerOptions = MessagePackSerializerOptions.Standard.WithCompression(MessagePackCompression.Lz4Block);

            private readonly TcpListener listener;
            private readonly TcpClient clientSide;
            private readonly TcpClient sessionSide;

            public Session Session { get; }

            public void CloseClientTransportWithReset()
            {
                clientSide.LingerState = new LingerOption(true, 0);
                clientSide.Close();
            }

            public LoopbackSessionHarness(
                AscNet.Common.Database.Character character,
                AscNet.Common.Database.Player? player = null,
                AscNet.Common.Database.Inventory? inventory = null,
                string sessionId = "equip-put-on-test",
                bool startClientLoop = true,
                bool authenticate = true,
                int receiveTimeout = 5000)
            {
                listener = new TcpListener(IPAddress.Loopback, port: 0);
                listener.Start();

                clientSide = new TcpClient(AddressFamily.InterNetwork)
                {
                    NoDelay = true,
                    ReceiveTimeout = receiveTimeout
                };
                clientSide.Connect((IPEndPoint)listener.LocalEndpoint);

                sessionSide = listener.AcceptTcpClient();
                sessionSide.NoDelay = true;
                Session = new Session(sessionId, sessionSide);
                if (authenticate)
                {
                    Session.Authenticate(
                        player ?? CreateDrawCompatibilityPlayer(character.Uid),
                        character,
                        CreateLoginAccountCompatibilityStage(character.Uid),
                        inventory ?? CreateDrawCompatibilityInventory(character.Uid, []));
                }
                if (startClientLoop)
                    Session.Start();
            }

            public static byte[] SerializeClientRequestFrame(string requestName, int packetId, object? request)
            {
                byte[] content = request is null ? [] : MessagePackSerialize(request.GetType(), request);
                return SerializeClientRequestFrame(requestName, packetId, content);
            }

            public static byte[] SerializeClientRequestFrameWithTotalLength(string requestName, int packetId, int totalFrameLength)
            {
                if (totalFrameLength <= sizeof(int))
                    throw new ArgumentOutOfRangeException(nameof(totalFrameLength), totalFrameLength, "Client request frame length must include a four-byte packet length prefix and an encrypted packet payload.");

                int low = 0;
                int high = Math.Max(1, totalFrameLength);
                byte[] highFrame = SerializeClientRequestFrame(requestName, packetId, CreateDeterministicPayload(high));
                while (highFrame.Length < totalFrameLength)
                {
                    if (high > totalFrameLength * 4)
                        throw new InvalidDataException($"Could not synthesize a {totalFrameLength}-byte {requestName} client frame; reached {highFrame.Length} bytes with {high} content bytes.");

                    low = high + 1;
                    high *= 2;
                    highFrame = SerializeClientRequestFrame(requestName, packetId, CreateDeterministicPayload(high));
                }

                while (low <= high)
                {
                    int mid = low + ((high - low) / 2);
                    byte[] frame = SerializeClientRequestFrame(requestName, packetId, CreateDeterministicPayload(mid));
                    if (frame.Length == totalFrameLength)
                        return frame;

                    if (frame.Length < totalFrameLength)
                        low = mid + 1;
                    else
                        high = mid - 1;
                }

                int searchStart = Math.Max(0, low - 4096);
                int searchEnd = low + 4096;
                for (int contentLength = searchStart; contentLength <= searchEnd; contentLength++)
                {
                    byte[] frame = SerializeClientRequestFrame(requestName, packetId, CreateDeterministicPayload(contentLength));
                    if (frame.Length == totalFrameLength)
                        return frame;
                }

                throw new InvalidDataException($"Could not synthesize a {totalFrameLength}-byte {requestName} client frame without brittle literal payload data.");
            }

            public void WriteClientBytes(ReadOnlySpan<byte> bytes)
            {
                clientSide.GetStream().Write(bytes);
            }

            private static byte[] SerializeClientRequestFrame(string requestName, int packetId, byte[] content)
            {
                Packet.Request request = new()
                {
                    Id = packetId,
                    Name = requestName,
                    Content = content
                };
                byte[] serializedPacket = MessagePackSerializer.Serialize(new Packet
                {
                    No = 0,
                    Type = Packet.ContentType.Request,
                    Content = MessagePackSerializer.Serialize(request)
                }, PacketSerializerOptions);
                Crypto.HaruCrypt.Encrypt(serializedPacket);

                byte[] frame = GC.AllocateUninitializedArray<byte>(serializedPacket.Length + sizeof(int));
                BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(0, sizeof(int)), serializedPacket.Length);
                serializedPacket.AsSpan().CopyTo(frame.AsSpan(sizeof(int)));
                return frame;
            }

            private static byte[] CreateDeterministicPayload(int length)
            {
                byte[] payload = GC.AllocateUninitializedArray<byte>(length);
                uint state = 0x9E3779B9;
                for (int index = 0; index < payload.Length; index++)
                {
                    state = unchecked((state * 1664525) + 1013904223);
                    payload[index] = (byte)(state >> 24);
                }

                return payload;
            }

            public Packet ReadPacket(string name)
            {
                NetworkStream stream = clientSide.GetStream();
                byte[] lengthBytes = ReadExact(stream, sizeof(int), $"{name} length");
                int packetLength = BinaryPrimitives.ReadInt32LittleEndian(lengthBytes);
                if (packetLength <= 0 || packetLength > 1 << 20)
                    throw new InvalidDataException($"{name}: invalid packet length {packetLength}.");

                byte[] packetBytes = ReadExact(stream, packetLength, name);
                Crypto.HaruCrypt.Decrypt(packetBytes);
                return MessagePackSerializer.Deserialize<Packet>(packetBytes, PacketSerializerOptions);
            }

            public bool TryReadAvailablePacket(string name, out Packet packet)
            {
                NetworkStream stream = clientSide.GetStream();
                if (!stream.DataAvailable)
                {
                    packet = default!;
                    return false;
                }

                packet = ReadPacket(name);
                return true;
            }

            public void SendClientPush(string name, byte[] content)
            {
                Packet.Push push = new()
                {
                    Name = name,
                    Content = content
                };
                byte[] serializedPacket = MessagePackSerializer.Serialize(new Packet
                {
                    No = 0,
                    Type = Packet.ContentType.Push,
                    Content = MessagePackSerializer.Serialize(push)
                }, PacketSerializerOptions);
                Crypto.HaruCrypt.Encrypt(serializedPacket);

                byte[] sendBytes = GC.AllocateUninitializedArray<byte>(serializedPacket.Length + sizeof(int));
                BinaryPrimitives.WriteInt32LittleEndian(sendBytes.AsSpan()[..sizeof(int)], serializedPacket.Length);
                Array.Copy(serializedPacket, 0, sendBytes, sizeof(int), serializedPacket.Length);
                clientSide.GetStream().Write(sendBytes);
            }

            public void Dispose()
            {
                clientSide.Close();
                sessionSide.Close();
                listener.Stop();
            }

            private static byte[] ReadExact(NetworkStream stream, int length, string name)
            {
                byte[] buffer = GC.AllocateUninitializedArray<byte>(length);
                int offset = 0;
                while (offset < length)
                {
                    int read;
                    try
                    {
                        read = stream.Read(buffer, offset, length - offset);
                    }
                    catch (IOException exception)
                    {
                        throw new InvalidDataException($"{name}: timed out waiting for session packet bytes.", exception);
                    }

                    if (read == 0)
                        throw new InvalidDataException($"{name}: session socket closed before {length} bytes were read.");

                    offset += read;
                }

                return buffer;
            }
        }

        private static void ValidateEquipOneKeyFeedBehavior(Type requestType, Type responseType)
        {
            Type equipModuleType = RequiredAscNetGameServerType("AscNet.GameServer.Handlers.EquipModule");
            Type operationInfoType = RequiredAscNetGameServerType("AscNet.GameServer.Handlers.EquipFeedOperationInfo");
            MethodInfo applyFeedOperations = RequiredMethod(
                equipModuleType,
                "ApplyFeedOperations",
                BindingFlags.Static | BindingFlags.NonPublic,
                [typeof(Session), requestType, typeof(EquipData), typeof(EquipTable), typeof(List<ItemTable>), typeof(List<EquipBreakThroughTable>), typeof(List<EquipTable>), typeof(Dictionary<int, int>), typeof(NotifyEquipDataList)]);
            MethodInfo consumeFeedItems = RequiredMethod(
                equipModuleType,
                "ConsumeFeedItems",
                BindingFlags.Static | BindingFlags.NonPublic,
                [typeof(Session), typeof(List<ItemTable>), typeof(int), typeof(int), operationInfoType, typeof(Dictionary<int, int>)]);
            MethodInfo consumeFeedEquips = RequiredMethod(
                equipModuleType,
                "ConsumeFeedEquips",
                BindingFlags.Static | BindingFlags.NonPublic,
                [typeof(Session), typeof(EquipData), typeof(EquipTable), typeof(List<EquipTable>), typeof(List<EquipBreakThroughTable>), typeof(int), operationInfoType, typeof(Dictionary<int, int>), typeof(NotifyEquipDataList)]);
            MethodInfo tryConsumeValidatedFeedEquips = RequiredMethod(
                equipModuleType,
                "TryConsumeValidatedFeedEquips",
                BindingFlags.Static | BindingFlags.NonPublic,
                [typeof(Session), typeof(EquipData), typeof(EquipTable), typeof(List<int>), typeof(List<EquipTable>), typeof(List<EquipBreakThroughTable>), typeof(Dictionary<int, int>), typeof(NotifyEquipDataList), typeof(int).MakeByRefType()]);
            MethodInfo applyEquipBreakthrough = RequiredMethod(
                equipModuleType,
                "ApplyEquipBreakthrough",
                BindingFlags.Static | BindingFlags.NonPublic,
                [typeof(EquipData), typeof(List<EquipBreakThroughTable>), typeof(Dictionary<int, int>)]);
            MethodInfo applyItemDeltas = RequiredMethod(
                equipModuleType,
                "ApplyItemDeltas",
                BindingFlags.Static | BindingFlags.NonPublic,
                [typeof(Session), typeof(Dictionary<int, int>), typeof(NotifyItemDataList)]);

            List<EquipTable> equipTables = TableReaderV2.Parse<EquipTable>();
            List<EquipBreakThroughTable> equipBreakThroughTables = TableReaderV2.Parse<EquipBreakThroughTable>();
            List<ItemTable> itemTables = TableReaderV2.Parse<ItemTable>();
            ItemTable equipExpItem = itemTables
                .Where(item =>
                {
                    var upgradeInfo = item.GetEquipUpgradeInfo();
                    return upgradeInfo.Exp > 0
                        && upgradeInfo.Cost > 0
                        && item.SubTypeParams.Count > 0
                        && item.SubTypeParams[0] == 1;
                })
                .OrderBy(item => item.GetEquipUpgradeInfo().Exp)
                .FirstOrDefault()
                ?? throw new InvalidDataException("EquipOneKeyFeedRequestHandler behavior: expected a current-client weapon equip exp item with an item and coin cost.");
            var equipExpItemUpgradeInfo = equipExpItem.GetEquipUpgradeInfo();

            const int targetLevel = 2;
            var lowRarityExplicitFeedCase = FindLowRarityWeaponExplicitFeedCase();
            EquipTable lowRarityTargetEquipTable = lowRarityExplicitFeedCase.Target;
            EquipTable lowRarityFeedEquipTable = lowRarityExplicitFeedCase.Feed;

            const int lowRarityTargetEquipId = 7001;
            const int lowRarityFeedEquipId = 7002;
            EquipData lowRarityTargetEquip = NewEquip(lowRarityTargetEquipId, lowRarityTargetEquipTable);
            EquipData lowRarityFeedEquip = NewEquip(lowRarityFeedEquipId, lowRarityFeedEquipTable);
            AscNet.Common.Database.Character lowRarityCharacter = NewCharacter(9001, lowRarityTargetEquip, lowRarityFeedEquip);
            Session lowRaritySession = NewSession(lowRarityCharacter, NewInventory(lowRarityCharacter.Uid));
            object lowRarityOperationInfo = NewOperationInfo([lowRarityFeedEquipId], null, null);
            Dictionary<int, int> lowRarityItemDeltas = new();
            NotifyEquipDataList lowRarityNotifyEquipDataList = new();

            int lowRarityFeedExp = (int)(consumeFeedEquips.Invoke(null, [lowRaritySession, lowRarityTargetEquip, lowRarityTargetEquipTable, equipTables, equipBreakThroughTables, targetLevel, lowRarityOperationInfo, lowRarityItemDeltas, lowRarityNotifyEquipDataList])
                ?? throw new InvalidDataException("EquipOneKeyFeedRequestHandler behavior: ConsumeFeedEquips returned nil for low-rarity explicit feed."));
            int expectedLowRarityFeedExp = AscNet.Common.Database.Character.ResolveEquipBreakThrough(
                lowRarityFeedEquip.TemplateId,
                lowRarityFeedEquip.Breakthrough)?.Exp
                ?? throw new InvalidDataException("EquipOneKeyFeedRequestHandler behavior: low-rarity feed progression is missing.");
            AssertEqual(expectedLowRarityFeedExp, lowRarityFeedExp, "EquipOneKeyFeedRequestHandler behavior applies full listed equip feed exp");
            AssertEqual(false, lowRarityCharacter.Equips.Any(equip => equip.Id == lowRarityFeedEquipId), "EquipOneKeyFeedRequestHandler behavior low-rarity explicit feed consumes listed equip");
            AssertIntegerList([lowRarityFeedEquipId], lowRarityNotifyEquipDataList.DeletedEquipIdList.Select(equipId => (long)equipId).ToArray(), "EquipOneKeyFeedRequestHandler behavior low-rarity explicit feed deleted equip ids");
            AssertEqual(lowRarityFeedExp * -10, lowRarityItemDeltas[AscNet.Common.Database.Inventory.Coin], "EquipOneKeyFeedRequestHandler behavior low-rarity explicit feed coin cost is based on full feed exp");
            if (lowRarityTargetEquip.Level <= targetLevel && lowRarityTargetEquip.Exp == 0)
                throw new InvalidDataException("EquipOneKeyFeedRequestHandler behavior incorrectly discarded feed exp beyond TargetLevel.");

            EquipTable capturedWeaponTargetTable = equipTables.Single(row => row.Id == 2655001);
            EquipTable capturedWeaponFodderTable = equipTables.Single(row => row.Id == 2013001);
            AssertEqual(65, capturedWeaponTargetTable.Type, "Captured request 0227 target weapon Type");
            AssertEqual(0, capturedWeaponTargetTable.Site, "Captured request 0227 target weapon Site");
            EquipData capturedWeaponTarget = NewEquip(2838, capturedWeaponTargetTable);
            EquipData capturedWeaponFodder = NewEquip(2954, capturedWeaponFodderTable);
            AscNet.Common.Database.Character capturedWeaponCharacter = NewCharacter(18408465, capturedWeaponTarget, capturedWeaponFodder);
            Session capturedWeaponSession = NewSession(capturedWeaponCharacter, NewInventory(capturedWeaponCharacter.Uid));
            Dictionary<int, int> capturedWeaponDeltas = new();
            NotifyEquipDataList capturedWeaponNotify = new();
            object capturedWeaponOperation = NewOperationInfo([2954], null, null);
            int capturedWeaponExp = (int)(consumeFeedEquips.Invoke(null,
                [capturedWeaponSession, capturedWeaponTarget, capturedWeaponTargetTable, equipTables, equipBreakThroughTables, 2, capturedWeaponOperation, capturedWeaponDeltas, capturedWeaponNotify])
                ?? throw new InvalidDataException("Captured request 0227 weapon fodder returned nil."));
            AssertEqual(100, capturedWeaponExp, "Captured request 0227 credits weapon fodder EXP");
            AssertEqual(false, capturedWeaponCharacter.Equips.Any(equip => equip.Id == 2954), "Captured request 0227 removes weapon fodder");
            AssertIntegerList([2954], capturedWeaponNotify.DeletedEquipIdList.Select(id => (long)id).ToArray(), "Captured request 0227 DeletedEquipIdList");
            AssertEqual(-1000, capturedWeaponDeltas[AscNet.Common.Database.Inventory.Coin], "Captured request 0227 Cog delta");

            EquipTable[] allThreeToFiveStarWeapons = equipTables
                .Where(table => table.Site == 0
                    && table.Star is >= 3 and <= 5
                    && AscNet.Common.Database.Character.IsOwnableEquipTemplate(table))
                .ToArray();
            AssertEqual(true, allThreeToFiveStarWeapons.Length > 0,
                "Current ownable 3-5 star weapon templates are available");
            foreach (EquipTable weapon in allThreeToFiveStarWeapons)
            {
                EquipBreakThroughTable progression = equipBreakThroughTables.FirstOrDefault(row =>
                        row.EquipId == weapon.Id && row.Times == 0)
                    ?? throw new InvalidDataException($"Weapon feed audit rejected template {weapon.Id}: missing breakthrough-0 progression.");
                if (progression.Exp <= 0)
                    throw new InvalidDataException($"Weapon feed audit rejected template {weapon.Id}: non-positive base EXP {progression.Exp}.");
            }

            var highRarityFeedCase = FindHighRarityWeaponFeedCase();
            EquipTable highRarityTargetEquipTable = highRarityFeedCase.Target;
            EquipTable normalWeaponFodderEquipTable = highRarityFeedCase.NormalWeaponFeed;
            EquipTable enhancementFodderEquipTable = highRarityFeedCase.EnhancementFeed;

            const int highRarityTargetEquipId = 7101;
            const int normalWeaponFodderEquipId = 7102;
            const int enhancementFodderEquipId = 7103;
            const int missingFodderEquipId = 7199;
            EquipData highRarityTargetEquip = NewEquip(highRarityTargetEquipId, highRarityTargetEquipTable);
            EquipData normalWeaponFodderEquip = NewEquip(normalWeaponFodderEquipId, normalWeaponFodderEquipTable);
            EquipData enhancementFodderEquip = NewEquip(enhancementFodderEquipId, enhancementFodderEquipTable);
            AscNet.Common.Database.Character highRarityCharacter = NewCharacter(9002, highRarityTargetEquip, normalWeaponFodderEquip, enhancementFodderEquip);
            Session highRaritySession = NewSession(highRarityCharacter, NewInventory(highRarityCharacter.Uid));
            object highRarityOperationInfo = NewOperationInfo([highRarityTargetEquipId, normalWeaponFodderEquipId, enhancementFodderEquipId, normalWeaponFodderEquipId, missingFodderEquipId], null, null);
            Dictionary<int, int> highRarityItemDeltas = new();
            NotifyEquipDataList highRarityNotifyEquipDataList = new();

            int highRarityLevelLimit = AscNet.Common.Database.Character.ResolveEquipBreakThrough(highRarityTargetEquip.TemplateId, highRarityTargetEquip.Breakthrough)?.LevelLimit
                ?? throw new InvalidDataException("EquipOneKeyFeedRequestHandler behavior: high-rarity target progression is missing.");
            int highRarityFeedExp = (int)(consumeFeedEquips.Invoke(null, [highRaritySession, highRarityTargetEquip, highRarityTargetEquipTable, equipTables, equipBreakThroughTables, highRarityLevelLimit, highRarityOperationInfo, highRarityItemDeltas, highRarityNotifyEquipDataList])
                ?? throw new InvalidDataException("EquipOneKeyFeedRequestHandler behavior: ConsumeFeedEquips returned nil for high-rarity explicit feed."));
            int expectedHighRarityFeedExp = highRarityFeedCase.NormalWeaponFeedExp + highRarityFeedCase.EnhancementFeedExp;
            AssertEqual(expectedHighRarityFeedExp, highRarityFeedExp, "EquipOneKeyFeedRequestHandler behavior high-rarity weapon consumes normal weapon and Type 99 feed exp");
            AssertEqual(false, highRarityCharacter.Equips.Any(equip => equip.Id == normalWeaponFodderEquipId), "EquipOneKeyFeedRequestHandler behavior high-rarity weapon consumes normal weapon fodder");
            AssertEqual(false, highRarityCharacter.Equips.Any(equip => equip.Id == enhancementFodderEquipId), "EquipOneKeyFeedRequestHandler behavior high-rarity weapon consumes Type 99 enhancement fodder");
            AssertIntegerList([normalWeaponFodderEquipId, enhancementFodderEquipId], highRarityNotifyEquipDataList.DeletedEquipIdList.Select(equipId => (long)equipId).ToArray(), "EquipOneKeyFeedRequestHandler behavior high-rarity exact deleted equip ids");
            AssertEqual(highRarityFeedExp * -10, highRarityItemDeltas[AscNet.Common.Database.Inventory.Coin], "EquipOneKeyFeedRequestHandler behavior high-rarity coin cost is based on full feed exp");

            const int directTargetEquipId = 7151;
            const int directWeaponFodderId = 7152;
            EquipData directTargetEquip = NewEquip(directTargetEquipId, highRarityTargetEquipTable);
            EquipData directWeaponFodder = NewEquip(directWeaponFodderId, normalWeaponFodderEquipTable);
            directWeaponFodder.Exp = 37;
            AscNet.Common.Database.Character directCharacter = NewCharacter(9051, directTargetEquip, directWeaponFodder);
            Session directSession = NewSession(directCharacter, NewInventory(directCharacter.Uid));
            Dictionary<int, int> directDeltas = new();
            NotifyEquipDataList directNotify = new();
            object[] directArguments = [directSession, directTargetEquip, highRarityTargetEquipTable, new List<int> { directWeaponFodderId }, equipTables, equipBreakThroughTables, directDeltas, directNotify, 0];
            bool directConsumed = (bool)(tryConsumeValidatedFeedEquips.Invoke(null, directArguments)
                ?? throw new InvalidDataException("EquipLevelUpRequest weapon fodder consumption returned nil."));
            int directFeedExp = (int)directArguments[8];
            AssertEqual(true, directConsumed, "EquipLevelUpRequest consumes compatible normal weapon fodder");
            AssertEqual(highRarityFeedCase.NormalWeaponFeedExp + 37, directFeedExp, "EquipLevelUpRequest credits configured base plus accumulated weapon EXP");
            AssertEqual(false, directCharacter.Equips.Any(equip => equip.Id == directWeaponFodderId), "EquipLevelUpRequest removes consumed weapon fodder");
            AssertIntegerList([directWeaponFodderId], directNotify.DeletedEquipIdList.Select(id => (long)id).ToArray(), "EquipLevelUpRequest emits exact DeletedEquipIdList");
            AssertEqual(directFeedExp * -10, directDeltas[AscNet.Common.Database.Inventory.Coin], "EquipLevelUpRequest charges weapon fodder coin cost");
            directCharacter.AddEquipExp(directTargetEquipId, directFeedExp);
            if (directTargetEquip.Level <= 1 && directTargetEquip.Exp == 0)
                throw new InvalidDataException("EquipLevelUpRequest weapon fodder did not increase target progress.");
            EquipData presetTarget = NewEquip(7_171, highRarityTargetEquipTable);
            EquipData presetFodder = NewEquip(7_172, normalWeaponFodderEquipTable);
            AscNet.Common.Database.Character presetCharacter =
                NewCharacter(9_053, presetTarget, presetFodder);
            Session presetSession = NewSession(
                presetCharacter,
                NewInventory(presetCharacter.Uid));
            presetSession.player.TeamPrefabs =
            [
                new TeamPrefabData
                {
                    EquipData = new()
                    {
                        [1] = new TeamPrefabEquipData
                        {
                            EquipDataDict = new()
                            {
                                [normalWeaponFodderEquipTable.Site] = new TeamPrefabEquipEntry
                                {
                                    EquipId = presetFodder.Id
                                }
                            }
                        }
                    }
                }
            ];
            Dictionary<int, int> presetDeltas = [];
            NotifyEquipDataList presetNotify = new();
            object[] presetArguments =
            [
                presetSession,
                presetTarget,
                highRarityTargetEquipTable,
                new List<int> { (int)presetFodder.Id },
                equipTables,
                equipBreakThroughTables,
                presetDeltas,
                presetNotify,
                0
            ];
            AssertEqual(
                false,
                (bool)(tryConsumeValidatedFeedEquips.Invoke(null, presetArguments)
                    ?? throw new InvalidDataException(
                        "EquipLevelUpRequest preset-protected fodder validation returned nil.")),
                "EquipLevelUpRequest rejects preset-protected fodder");
            AssertEqual(
                true,
                presetCharacter.Equips.Any(equip => equip.Id == presetFodder.Id),
                "EquipLevelUpRequest preserves preset-protected fodder");
            AssertEqual(0, presetNotify.DeletedEquipIdList.Count,
                "EquipLevelUpRequest preset-protected fodder emits no deletion");
            AssertEqual(0, presetDeltas.Count,
                "EquipLevelUpRequest preset-protected fodder charges nothing");


            EquipData atomicTarget = NewEquip(7161, highRarityTargetEquipTable);
            EquipData atomicFodder = NewEquip(7162, normalWeaponFodderEquipTable);
            AscNet.Common.Database.Character atomicCharacter = NewCharacter(9052, atomicTarget, atomicFodder);
            Session atomicSession = NewSession(atomicCharacter, NewInventory(atomicCharacter.Uid));
            Dictionary<int, int> atomicDeltas = new();
            NotifyEquipDataList atomicNotify = new();
            object[] atomicArguments = [atomicSession, atomicTarget, highRarityTargetEquipTable, new List<int> { 7162, missingFodderEquipId }, equipTables, equipBreakThroughTables, atomicDeltas, atomicNotify, 0];
            bool atomicConsumed = (bool)(tryConsumeValidatedFeedEquips.Invoke(null, atomicArguments)
                ?? throw new InvalidDataException("EquipLevelUpRequest invalid fodder validation returned nil."));
            AssertEqual(false, atomicConsumed, "EquipLevelUpRequest rejects a list containing nonexistent fodder");
            AssertEqual(true, atomicCharacter.Equips.Any(equip => equip.Id == 7162), "EquipLevelUpRequest invalid list does not partially remove valid fodder");
            AssertEqual(0, atomicNotify.DeletedEquipIdList.Count, "EquipLevelUpRequest invalid list emits no deletion");
            AssertEqual(0, atomicDeltas.Count, "EquipLevelUpRequest invalid list charges nothing");

            EquipTable liveRecycleTargetTable = equipTables.Single(row => row.Id == 2025001);
            EquipTable liveRecycleFodderTable = equipTables.Single(row => row.Id == 2014001);
            EquipData recycledTarget = NewEquip(533, liveRecycleTargetTable);
            EquipData recycledFodder = NewEquip(588, liveRecycleFodderTable);
            recycledFodder.IsRecycle = true;
            AscNet.Common.Database.Character recycledCharacter = NewCharacter(9053, recycledTarget, recycledFodder);
            Session recycledSession = NewSession(recycledCharacter, NewInventory(recycledCharacter.Uid));
            Dictionary<int, int> recycledDeltas = new();
            NotifyEquipDataList recycledNotify = new();
            object recycledOperation = NewOperationInfo([588], null, null);
            int recycledExp = (int)(consumeFeedEquips.Invoke(null,
                [recycledSession, recycledTarget, liveRecycleTargetTable, equipTables, equipBreakThroughTables, 2, recycledOperation, recycledDeltas, recycledNotify])
                ?? throw new InvalidDataException("Live recycled-marked OneKeyFeed fodder returned nil."));
            if (recycledExp <= 0)
                throw new InvalidDataException("Live recycled-marked OneKeyFeed weapon did not contribute EXP.");
            AssertEqual(false, recycledCharacter.Equips.Any(equip => equip.Id == 588), "EquipOneKeyFeed consumes visible recycled-marked fodder");
            AssertIntegerList([588], recycledNotify.DeletedEquipIdList.Select(id => (long)id).ToArray(), "EquipOneKeyFeed recycled-marked fodder deletion");
            AssertEqual(recycledExp * -10, recycledDeltas[AscNet.Common.Database.Inventory.Coin], "EquipOneKeyFeed recycled-marked fodder coin cost");

            EquipData directRecycleTarget = NewEquip(733, liveRecycleTargetTable);
            EquipData directRecycleFodder = NewEquip(788, liveRecycleFodderTable);
            directRecycleFodder.IsRecycle = true;
            AscNet.Common.Database.Character directRecycleCharacter = NewCharacter(9055, directRecycleTarget, directRecycleFodder);
            Session directRecycleSession = NewSession(directRecycleCharacter, NewInventory(directRecycleCharacter.Uid));
            Dictionary<int, int> directRecycleDeltas = new();
            NotifyEquipDataList directRecycleNotify = new();
            object[] directRecycleArguments = [directRecycleSession, directRecycleTarget, liveRecycleTargetTable, new List<int> { 788 }, equipTables, equipBreakThroughTables, directRecycleDeltas, directRecycleNotify, 0];
            AssertEqual(true, (bool)(tryConsumeValidatedFeedEquips.Invoke(null, directRecycleArguments)
                ?? throw new InvalidDataException("Direct recycled-marked weapon fodder returned nil.")), "EquipLevelUpRequest accepts visible recycled-marked fodder");
            AssertEqual(false, directRecycleCharacter.Equips.Any(equip => equip.Id == 788), "EquipLevelUpRequest consumes recycled-marked fodder");
            AssertIntegerList([788], directRecycleNotify.DeletedEquipIdList.Select(id => (long)id).ToArray(), "EquipLevelUpRequest recycled-marked fodder deletion");

            EquipData overflowTarget = NewEquip(7181, capturedWeaponTargetTable);
            EquipData overflowFodder = NewEquip(7182, capturedWeaponFodderTable);
            EquipData secondOverflowFodder = NewEquip(7183, capturedWeaponFodderTable);
            overflowFodder.Exp = int.MaxValue / 20;
            secondOverflowFodder.Exp = int.MaxValue / 20;
            AscNet.Common.Database.Character overflowCharacter = NewCharacter(9054, overflowTarget, overflowFodder, secondOverflowFodder);
            Session overflowSession = NewSession(overflowCharacter, NewInventory(overflowCharacter.Uid));
            Dictionary<int, int> overflowDeltas = new();
            NotifyEquipDataList overflowNotify = new();
            object[] overflowArguments = [overflowSession, overflowTarget, capturedWeaponTargetTable, new List<int> { 7182, 7183 }, equipTables, equipBreakThroughTables, overflowDeltas, overflowNotify, 0];
            AssertEqual(false, (bool)(tryConsumeValidatedFeedEquips.Invoke(null, overflowArguments)
                ?? throw new InvalidDataException("Aggregate-overflowing EquipLevelUp fodder returned nil.")), "EquipLevelUpRequest rejects aggregate equipment coin overflow");
            AssertEqual(true, overflowCharacter.Equips.Any(equip => equip.Id == 7182), "EquipLevelUpRequest aggregate overflow preserves first fodder");
            AssertEqual(true, overflowCharacter.Equips.Any(equip => equip.Id == 7183), "EquipLevelUpRequest aggregate overflow preserves second fodder");
            AssertEqual(0, overflowNotify.DeletedEquipIdList.Count, "EquipLevelUpRequest aggregate overflow emits no deletion");
            AssertEqual(0, overflowDeltas.Count, "EquipLevelUpRequest aggregate overflow charges nothing");

            int itemTargetRequiredExp = FreshRequiredExpToTargetLevel(highRarityTargetEquipTable);
            int itemUseCount = itemTargetRequiredExp / equipExpItemUpgradeInfo.Exp + 1;
            int expectedItemExp = equipExpItemUpgradeInfo.Exp * itemUseCount;
            if (expectedItemExp <= itemTargetRequiredExp)
                throw new InvalidDataException($"EquipOneKeyFeedRequestHandler behavior: expected item exp {expectedItemExp} to exceed target-level gap {itemTargetRequiredExp}.");
            const int itemTargetEquipId = 7201;
            int initialItemCount = itemUseCount + 2;
            int initialCoinCount = equipExpItemUpgradeInfo.Cost * itemUseCount + 5000;
            EquipData itemTargetEquip = NewEquip(itemTargetEquipId, highRarityTargetEquipTable);
            AscNet.Common.Database.Character itemCharacter = NewCharacter(9003, itemTargetEquip);
            AscNet.Common.Database.Inventory itemInventory = NewInventory(

                itemCharacter.Uid,
                new Item { Id = equipExpItem.Id, Count = initialItemCount },
                new Item { Id = AscNet.Common.Database.Inventory.Coin, Count = initialCoinCount });
            EquipData expectedItemTargetEquip = NewEquip(7299, highRarityTargetEquipTable);
            AscNet.Common.Database.Character expectedItemCharacter = NewCharacter(9099, expectedItemTargetEquip);
            expectedItemCharacter.AddEquipExp((int)expectedItemTargetEquip.Id, expectedItemExp);
            Session itemSession = NewSession(itemCharacter, itemInventory);
            object itemOperationInfo = NewOperationInfo(null, [equipExpItem.Id], [itemUseCount]);
            Dictionary<int, int> itemDeltas = new();

            int itemExp = (int)(consumeFeedItems.Invoke(null, [itemSession, itemTables, itemTargetEquipId, targetLevel, itemOperationInfo, itemDeltas])
                ?? throw new InvalidDataException("EquipOneKeyFeedRequestHandler behavior: ConsumeFeedItems returned nil."));
            AssertEqual(expectedItemExp, itemExp, "EquipOneKeyFeedRequestHandler behavior applies full discrete item exp");
            AssertEqual(itemUseCount * -1, itemDeltas[equipExpItem.Id], "EquipOneKeyFeedRequestHandler behavior item feed consumes every requested material");
            AssertEqual(equipExpItemUpgradeInfo.Cost * itemUseCount * -1, itemDeltas[AscNet.Common.Database.Inventory.Coin], "EquipOneKeyFeedRequestHandler behavior item feed charges every requested material");
            AssertEqual(expectedItemTargetEquip.Level, itemTargetEquip.Level, "EquipOneKeyFeedRequestHandler behavior preserves discrete item overflow level progress");
            AssertEqual(expectedItemTargetEquip.Exp, itemTargetEquip.Exp, "EquipOneKeyFeedRequestHandler behavior preserves discrete item overflow exp");

            EquipTable capturedMemoryTable = equipTables.Single(row => row.Id == 3045071);
            ItemTable capturedMemoryEnhancer = itemTables.Single(row => row.Id == 31204);
            EquipData capturedMemory = NewEquip(2599, capturedMemoryTable);
            AscNet.Common.Database.Character capturedMemoryCharacter = NewCharacter(18408461, capturedMemory);
            Session capturedMemorySession = NewSession(capturedMemoryCharacter, NewInventory(
                capturedMemoryCharacter.Uid,
                new Item { Id = 31204, Count = 1 },
                new Item { Id = AscNet.Common.Database.Inventory.Coin, Count = 100_000 }));
            object capturedMemoryOperation = NewOperationInfo(null, [31204], [1]);
            Dictionary<int, int> capturedMemoryDeltas = new();
            int capturedMemoryExp = (int)(consumeFeedItems.Invoke(null,
                [capturedMemorySession, itemTables, 2599, 2, capturedMemoryOperation, capturedMemoryDeltas])
                ?? throw new InvalidDataException("Captured EquipOneKeyFeedRequest returned nil."));
            AssertEqual(300, capturedMemoryExp, "Captured EquipOneKeyFeedRequest applies full Memory Enhancer IV exp");
            AssertEqual(9, capturedMemory.Level, "Captured EquipOneKeyFeedResponse Level");
            AssertEqual(30, capturedMemory.Exp, "Captured EquipOneKeyFeedResponse Exp");
            AssertEqual(-1, capturedMemoryDeltas[31204], "Captured EquipOneKeyFeedRequest Memory Enhancer IV consumption");
            AssertEqual(-3000, capturedMemoryDeltas[AscNet.Common.Database.Inventory.Coin], "Captured EquipOneKeyFeedRequest coin consumption");

            EquipData capturedCrossSlotTarget = NewEquip(2600, equipTables.Single(row => row.Id == 3055071));
            (int Id, int TemplateId)[] capturedCrossSlotFeedSpecs =
            [
                (2977, 3944001),
                (2973, 3914001),
                (2974, 3014001),
                (2975, 3014003),
                (2984, 3914001),
                (2985, 3914001),
                (2986, 3914001),
                (2979, 3913001),
                (2982, 3914001),
                (2983, 3914001)
            ];
            EquipData[] capturedCrossSlotFeedEquips = capturedCrossSlotFeedSpecs
                .Select(spec => NewEquip(spec.Id, equipTables.Single(row => row.Id == spec.TemplateId)))
                .ToArray();
            AscNet.Common.Database.Character capturedCrossSlotCharacter = NewCharacter(
                18408464,
                [capturedCrossSlotTarget, .. capturedCrossSlotFeedEquips]);
            Session capturedCrossSlotSession = NewSession(capturedCrossSlotCharacter, NewInventory(capturedCrossSlotCharacter.Uid));
            object capturedCrossSlotRequest = Activator.CreateInstance(requestType)
                ?? throw new InvalidDataException("Captured cross-slot EquipOneKeyFeedRequest could not be created.");
            SetRequiredIntegerMember(capturedCrossSlotRequest, "EquipId", 2600);
            SetRequiredIntegerMember(capturedCrossSlotRequest, "TargetBreakthrough", 4);
            SetRequiredIntegerMember(capturedCrossSlotRequest, "TargetLevel", 45);
            System.Collections.IList capturedCrossSlotOperations = CreateListInstance(
                MemberValueType(RequiredDataMember(requestType, "OperationInfos")),
                "Captured cross-slot EquipOneKeyFeedRequest OperationInfos");
            capturedCrossSlotOperations.Add(NewOperationInfo([2977, 2973, 2974, 2975], null, null));
            capturedCrossSlotOperations.Add(NewBreakthroughOperation());
            capturedCrossSlotOperations.Add(NewOperationInfo([2984, 2985, 2986, 2979, 2982, 2983], [31204], [1]));
            capturedCrossSlotOperations.Add(NewBreakthroughOperation());
            capturedCrossSlotOperations.Add(NewOperationInfo(null, [31204], [11]));
            capturedCrossSlotOperations.Add(NewBreakthroughOperation());
            capturedCrossSlotOperations.Add(NewOperationInfo(null, [31204], [16]));
            capturedCrossSlotOperations.Add(NewBreakthroughOperation());
            capturedCrossSlotOperations.Add(NewOperationInfo(null, [31204], [22]));
            SetRequiredMemberValue(capturedCrossSlotRequest, "OperationInfos", capturedCrossSlotOperations);
            Dictionary<int, int> capturedCrossSlotDeltas = new();
            NotifyEquipDataList capturedCrossSlotNotify = new();
            applyFeedOperations.Invoke(null,
            [
                capturedCrossSlotSession,
                capturedCrossSlotRequest,
                capturedCrossSlotTarget,
                equipTables.Single(row => row.Id == 3055071),
                itemTables,
                equipBreakThroughTables,
                equipTables,
                capturedCrossSlotDeltas,
                capturedCrossSlotNotify
            ]);
            AssertEqual(4, capturedCrossSlotTarget.Breakthrough, "Captured request 0041 final Breakthrough");
            AssertEqual(45, capturedCrossSlotTarget.Level, "Captured request 0041 final Level");
            AssertEqual(210, capturedCrossSlotTarget.Exp, "Captured request 0041 final Exp");
            AssertIntegerList(
                capturedCrossSlotFeedSpecs.Select(spec => (long)spec.Id).ToArray(),
                capturedCrossSlotNotify.DeletedEquipIdList.Select(id => (long)id).ToArray(),
                "Captured request 0041 consumes cross-slot Memory fodder");

            object NewBreakthroughOperation()
            {
                object operation = NewOperationInfo(null, null, null);
                SetRequiredIntegerMember(operation, "OperationType", 2);
                return operation;
            }

            EquipTable capturedMultiStageTable = equipTables.Single(row => row.Id == 3036008);
            EquipData capturedMultiStageMemory = NewEquip(1607, capturedMultiStageTable);
            AscNet.Common.Database.Character capturedMultiStageCharacter = NewCharacter(18408462, capturedMultiStageMemory);
            Session capturedMultiStageSession = NewSession(capturedMultiStageCharacter, NewInventory(capturedMultiStageCharacter.Uid));
            object capturedMultiStageRequest = Activator.CreateInstance(requestType)
                ?? throw new InvalidDataException("Captured multi-stage EquipOneKeyFeedRequest could not be created.");
            SetRequiredIntegerMember(capturedMultiStageRequest, "EquipId", 1607);
            SetRequiredIntegerMember(capturedMultiStageRequest, "TargetBreakthrough", 4);
            SetRequiredIntegerMember(capturedMultiStageRequest, "TargetLevel", 45);
            System.Collections.IList capturedMultiStageOperations = CreateListInstance(
                MemberValueType(RequiredDataMember(requestType, "OperationInfos")),
                "Captured multi-stage EquipOneKeyFeedRequest OperationInfos");
            int[] capturedEnhancerCounts = [6, 10, 14, 21, 29];
            for (int index = 0; index < capturedEnhancerCounts.Length; index++)
            {
                capturedMultiStageOperations.Add(NewOperationInfo(null, [31204], [capturedEnhancerCounts[index]]));
                if (index < capturedEnhancerCounts.Length - 1)
                {
                    object breakthroughOperation = NewOperationInfo(null, null, null);
                    SetRequiredIntegerMember(breakthroughOperation, "OperationType", 2);
                    capturedMultiStageOperations.Add(breakthroughOperation);
                }
            }
            SetRequiredMemberValue(capturedMultiStageRequest, "OperationInfos", capturedMultiStageOperations);
            Dictionary<int, int> capturedMultiStageDeltas = new();
            applyFeedOperations.Invoke(null,
            [
                capturedMultiStageSession,
                capturedMultiStageRequest,
                capturedMultiStageMemory,
                capturedMultiStageTable,
                itemTables,
                equipBreakThroughTables,
                equipTables,
                capturedMultiStageDeltas,
                new NotifyEquipDataList()
            ]);
            AssertEqual(4, capturedMultiStageMemory.Breakthrough, "Captured request 0078 final Breakthrough");
            AssertEqual(45, capturedMultiStageMemory.Level, "Captured request 0078 final Level");
            AssertEqual(110, capturedMultiStageMemory.Exp, "Captured request 0078 final Exp");
            AssertEqual(-80, capturedMultiStageDeltas[31204], "Captured request 0078 Memory Enhancer IV delta");
            AssertEqual(-340_000, capturedMultiStageDeltas[AscNet.Common.Database.Inventory.Coin], "Captured request 0078 Cog delta");
            AssertEqual(-10, capturedMultiStageDeltas[40100], "Captured request 0078 40100 delta");
            AssertEqual(-14, capturedMultiStageDeltas[40104], "Captured request 0078 40104 delta");
            AssertEqual(-8, capturedMultiStageDeltas[40110], "Captured request 0078 40110 delta");
            AssertEqual(-8, capturedMultiStageDeltas[40114], "Captured request 0078 40114 delta");

            EquipData aifeLevelOne = NewEquip(8101, equipTables.Single(row => row.Id == 3015002));
            EquipData cunninghamLevelSixteen = NewEquip(8102, equipTables.Single(row => row.Id == 3024004));
            cunninghamLevelSixteen.Level = 16;
            cunninghamLevelSixteen.Breakthrough = 1;
            EquipData cunninghamLevelTwentySix = NewEquip(8103, equipTables.Single(row => row.Id == 3014004));
            cunninghamLevelTwentySix.Level = 26;
            cunninghamLevelTwentySix.Breakthrough = 3;
            AscNet.Common.Database.Character namedMemoryCharacter = NewCharacter(
                18408463,
                aifeLevelOne,
                cunninghamLevelSixteen,
                cunninghamLevelTwentySix);
            Session namedMemorySession = NewSession(namedMemoryCharacter, NewInventory(namedMemoryCharacter.Uid));
            ApplyNamedMemoryFeed(aifeLevelOne);
            ApplyNamedMemoryFeed(cunninghamLevelSixteen);
            ApplyNamedMemoryFeed(cunninghamLevelTwentySix);
            if (aifeLevelOne.Level <= 1)
                throw new InvalidDataException("Aife failed to enhance from level 1.");
            if (cunninghamLevelSixteen.Level <= 16)
                throw new InvalidDataException("Cunningham failed to enhance from level 16 at breakthrough 1.");
            if (cunninghamLevelTwentySix.Level <= 26)
                throw new InvalidDataException("Cunningham failed to enhance from level 26 at breakthrough 3.");

            int exhaustiveMemoryCount = 0;
            foreach (EquipTable memoryTable in equipTables.Where(row =>
                row.Type == 0
                && AscNet.Common.Database.Character.IsOwnableEquipTemplate(row)))
            {
                List<EquipBreakThroughTable> memoryProgression = equipBreakThroughTables
                    .Where(row => row.EquipId == memoryTable.Id)
                    .OrderBy(row => row.Times)
                    .ToList();
                if (memoryProgression.Count == 0)
                    throw new InvalidDataException($"Memory {memoryTable.Id} has no progression chain.");

                EquipData memory = NewEquip(900_000 + exhaustiveMemoryCount, memoryTable);
                AscNet.Common.Database.Character memoryCharacter = NewCharacter(200_000 + exhaustiveMemoryCount, memory);
                foreach (EquipBreakThroughTable stage in memoryProgression)
                {
                    AssertEqual(stage.Times, memory.Breakthrough, $"Memory {memoryTable.Id} breakthrough stage");
                    int requiredExp = memoryCharacter.GetEquipExpRequiredToReach((int)memory.Id, stage.LevelLimit);
                    memoryCharacter.AddEquipExp((int)memory.Id, requiredExp);
                    AssertEqual(stage.LevelLimit, memory.Level, $"Memory {memoryTable.Id} reaches stage {stage.Times} cap");

                    if (stage.Times < memoryProgression[^1].Times)
                    {
                        applyEquipBreakthrough.Invoke(null, [memory, equipBreakThroughTables, new Dictionary<int, int>()]);
                        AssertEqual(stage.Times + 1, memory.Breakthrough, $"Memory {memoryTable.Id} advances breakthrough");
                        AssertEqual(1, memory.Level, $"Memory {memoryTable.Id} breakthrough resets level");
                        AssertEqual(0, memory.Exp, $"Memory {memoryTable.Id} breakthrough resets EXP");
                    }
                }

                EquipBreakThroughTable terminalStage = memoryProgression[^1];
                AssertEqual(terminalStage.Times, memory.Breakthrough, $"Memory {memoryTable.Id} terminal breakthrough");
                AssertEqual(terminalStage.LevelLimit, memory.Level, $"Memory {memoryTable.Id} terminal level");
                exhaustiveMemoryCount++;
            }
            AssertEqual(true, exhaustiveMemoryCount > 0,
                "Every ownable current-client Memory reaches its configured maximum");

            void ApplyNamedMemoryFeed(EquipData memory)
            {
                object request = Activator.CreateInstance(requestType)
                    ?? throw new InvalidDataException("Named Memory EquipOneKeyFeedRequest could not be created.");
                SetRequiredIntegerMember(request, "EquipId", (int)memory.Id);
                SetRequiredIntegerMember(request, "TargetBreakthrough", memory.Breakthrough);
                SetRequiredIntegerMember(request, "TargetLevel", memory.Level + 1);
                System.Collections.IList operations = CreateListInstance(
                    MemberValueType(RequiredDataMember(requestType, "OperationInfos")),
                    "Named Memory EquipOneKeyFeedRequest OperationInfos");
                operations.Add(NewOperationInfo(null, [31204], [1]));
                SetRequiredMemberValue(request, "OperationInfos", operations);
                Dictionary<int, int> deltas = new();
                applyFeedOperations.Invoke(null,
                [
                    namedMemorySession,
                    request,
                    memory,
                    equipTables.Single(row => row.Id == memory.TemplateId),
                    itemTables,
                    equipBreakThroughTables,
                    equipTables,
                    deltas,
                    new NotifyEquipDataList()
                ]);
                AssertEqual(-1, deltas[31204], $"Named Memory {memory.TemplateId} enhancer delta");
                AssertEqual(-3000, deltas[AscNet.Common.Database.Inventory.Coin], $"Named Memory {memory.TemplateId} Cog delta");
            }
            NotifyItemDataList notifyItemDataList = new();
            applyItemDeltas.Invoke(null, [itemSession, itemDeltas, notifyItemDataList]);
            Item notifiedExpItem = notifyItemDataList.ItemDataList.Single(item => item.Id == equipExpItem.Id);
            Item notifiedCoin = notifyItemDataList.ItemDataList.Single(item => item.Id == AscNet.Common.Database.Inventory.Coin);
            AssertEqual(initialItemCount - itemUseCount, notifiedExpItem.Count, "EquipOneKeyFeedRequestHandler behavior NotifyItemDataList consumed requested material count");
            AssertEqual(initialCoinCount - equipExpItemUpgradeInfo.Cost * itemUseCount, notifiedCoin.Count, "EquipOneKeyFeedRequestHandler behavior NotifyItemDataList consumed requested coin cost");

            EquipData versionGapMemory = new()
            {
                Id = 7302,
                TemplateId = 3016061,
                Level = 26,
                Exp = 0,
                Breakthrough = 2,
                ResonanceInfo = [],
                UnconfirmedResonanceInfo = [],
                AwakeSlotList = [],
                WeaponOverrunData = new()
            };
            AscNet.Common.Database.Character versionGapCharacter = NewCharacter(9004, versionGapMemory);
            int versionGapNextLevelExp = versionGapCharacter.GetEquipExpRequiredToReach((int)versionGapMemory.Id, 27);
            if (versionGapNextLevelExp <= 0)
                throw new InvalidDataException("Version-gap Memory progression did not resolve the next level requirement.");
            versionGapCharacter.AddEquipExp((int)versionGapMemory.Id, versionGapNextLevelExp);
            AssertEqual(27, versionGapMemory.Level, "Version-gap Memory enhances beyond level 26");
            AssertEqual(3016061, (int)versionGapMemory.TemplateId, "Version-gap Memory enhancement preserves template identity");
            versionGapCharacter.AddEquipExp((int)versionGapMemory.Id, int.MaxValue);
            AssertEqual(35, versionGapMemory.Level, "Version-gap Memory enhancement respects breakthrough cap");
            Dictionary<int, int> versionGapBreakthroughDeltas = new();
            applyEquipBreakthrough.Invoke(null, [versionGapMemory, equipBreakThroughTables, versionGapBreakthroughDeltas]);
            AssertEqual(3, versionGapMemory.Breakthrough, "Version-gap Memory breakthrough advances");
            AssertEqual(1, versionGapMemory.Level, "Version-gap Memory breakthrough resets level");
            AssertEqual(0, versionGapMemory.Exp, "Version-gap Memory breakthrough clears capped exp");
            if (versionGapBreakthroughDeltas.Count == 0)
                throw new InvalidDataException("Version-gap Memory breakthrough omitted configured material costs.");

            object response = Activator.CreateInstance(responseType)
                ?? throw new InvalidDataException("EquipOneKeyFeedRequestHandler behavior: expected response to have a public parameterless constructor.");
            SetRequiredIntegerMember(response, "Code", 0);
            SetRequiredIntegerMember(response, "Breakthrough", highRarityTargetEquip.Breakthrough);
            SetRequiredIntegerMember(response, "Level", highRarityTargetEquip.Level);
            SetRequiredIntegerMember(response, "Exp", (int)highRarityTargetEquip.Exp);
            System.Collections.IList operationInfos = CreateListInstance(MemberValueType(RequiredDataMember(requestType, "OperationInfos")), "EquipOneKeyFeedRequestHandler behavior OperationInfos");
            operationInfos.Add(highRarityOperationInfo);
            SetRequiredIntegerMember(response, "SuccessTimes", operationInfos.Count);
            object roundTripResponse = MessagePackRoundTrip(responseType, response);
            AssertEqual(0, GetRequiredIntegerMember(roundTripResponse, "Code"), "EquipOneKeyFeedRequestHandler behavior response Code");
            AssertEqual(highRarityTargetEquip.Breakthrough, GetRequiredIntegerMember(roundTripResponse, "Breakthrough"), "EquipOneKeyFeedRequestHandler behavior response final Breakthrough");
            AssertEqual(highRarityTargetEquip.Level, GetRequiredIntegerMember(roundTripResponse, "Level"), "EquipOneKeyFeedRequestHandler behavior response final Level");
            AssertEqual((int)highRarityTargetEquip.Exp, GetRequiredIntegerMember(roundTripResponse, "Exp"), "EquipOneKeyFeedRequestHandler behavior response final Exp");
            AssertEqual(operationInfos.Count, GetRequiredIntegerMember(roundTripResponse, "SuccessTimes"), "EquipOneKeyFeedRequestHandler behavior response SuccessTimes");

            object materiallessRequest = Activator.CreateInstance(requestType)
                ?? throw new InvalidDataException("Materialless EquipOneKeyFeedRequest could not be created.");
            SetRequiredIntegerMember(materiallessRequest, "EquipId", lowRarityTargetEquipId);
            SetRequiredIntegerMember(materiallessRequest, "TargetBreakthrough", lowRarityTargetEquip.Breakthrough);
            SetRequiredIntegerMember(materiallessRequest, "TargetLevel", targetLevel);
            System.Collections.IList materiallessOperations = CreateListInstance(
                MemberValueType(RequiredDataMember(requestType, "OperationInfos")),
                "Materialless EquipOneKeyFeedRequest OperationInfos");
            materiallessOperations.Add(NewOperationInfo(null, null, null));
            SetRequiredMemberValue(materiallessRequest, "OperationInfos", materiallessOperations);
            int materiallessStartingLevel = lowRarityTargetEquip.Level;
            int materiallessStartingExp = lowRarityTargetEquip.Exp;
            Dictionary<int, int> materiallessDeltas = new();
            applyFeedOperations.Invoke(null,
            [
                lowRaritySession,
                materiallessRequest,
                lowRarityTargetEquip,
                lowRarityTargetEquipTable,
                itemTables,
                equipBreakThroughTables,
                equipTables,
                materiallessDeltas,
                new NotifyEquipDataList()
            ]);
            AssertEqual(materiallessStartingLevel, lowRarityTargetEquip.Level, "Materialless level-up operation grants no synthetic EXP");
            AssertEqual(materiallessStartingExp, lowRarityTargetEquip.Exp, "Materialless level-up operation preserves EXP");
            AssertEqual(0, materiallessDeltas.Count, "Materialless level-up operation charges no Cogs");

            (EquipTable Target, EquipTable Feed, int FeedExp) FindLowRarityWeaponExplicitFeedCase()
            {
                foreach (EquipTable target in equipTables
                    .Where(equip => AscNet.Common.Database.Character.IsOwnableEquipTemplate(equip)
                        && equip.Type == 1
                        && equip.Quality <= 3
                        && equip.Site == 0)
                    .OrderBy(equip => equip.Id))
                {
                    int requiredExp = FreshRequiredExpToTargetLevel(target);
                    if (requiredExp <= 0)
                        continue;

                    foreach (EquipTable feed in equipTables
                        .Where(equip => AscNet.Common.Database.Character.IsOwnableEquipTemplate(equip)
                            && equip.Id != target.Id
                            && equip.Site == 0
                            && equip.Type != 99)
                        .OrderBy(equip => equip.Id))
                    {
                        int feedExp = BaseFeedExp(feed);
                        var finalState = SimulateFinalState(target, feedExp);
                        if (feedExp > requiredExp && finalState.Level > targetLevel && finalState.Exp > 0)
                            return (target, feed, feedExp);
                    }
                }

                throw new InvalidDataException("EquipOneKeyFeedRequestHandler behavior: expected a low-rarity weapon and explicit equip feed that carries surplus exp beyond TargetLevel.");
            }

            (EquipTable Target, EquipTable NormalWeaponFeed, EquipTable EnhancementFeed, int NormalWeaponFeedExp, int EnhancementFeedExp) FindHighRarityWeaponFeedCase()
            {
                foreach (EquipTable target in equipTables
                    .Where(equip => AscNet.Common.Database.Character.IsOwnableEquipTemplate(equip)
                        && equip.Type == 1
                        && equip.Quality > 3
                        && equip.Site == 0)
                    .OrderBy(equip => equip.Id))
                {
                    int requiredExp = FreshRequiredExpToTargetLevel(target);
                    if (requiredExp <= 0)
                        continue;
                    EquipTable? normalWeaponFeed = equipTables
                        .Where(equip => AscNet.Common.Database.Character.IsOwnableEquipTemplate(equip)
                            && equip.Type == 1
                            && equip.Site == 0
                            && BaseFeedExp(equip) > 0)
                        .OrderBy(equip => equip.Id)
                        .FirstOrDefault();
                    EquipTable? enhancementFeed = equipTables
                        .Where(equip => equip.Type == 99
                            && equip.Site == target.Site
                            && BaseFeedExp(equip) > 0)
                        .OrderBy(equip => equip.Id)
                        .FirstOrDefault();
                    if (normalWeaponFeed is not null && enhancementFeed is not null)
                        return (target, normalWeaponFeed, enhancementFeed, BaseFeedExp(normalWeaponFeed), BaseFeedExp(enhancementFeed));
                }

                throw new InvalidDataException("EquipOneKeyFeedRequestHandler behavior: expected a high-rarity weapon with normal weapon and Type 99 feed materials.");
            }

            int FreshRequiredExpToTargetLevel(EquipTable target)
            {
                const int probeEquipId = 1;
                EquipData probeEquip = NewEquip(probeEquipId, target);
                AscNet.Common.Database.Character probeCharacter = NewCharacter(9999, probeEquip);
                return probeCharacter.GetEquipExpRequiredToReach(probeEquipId, targetLevel);
            }

            (int Level, int Exp) SimulateFinalState(EquipTable target, int feedExp)
            {
                const int probeEquipId = 2;
                EquipData probeEquip = NewEquip(probeEquipId, target);
                AscNet.Common.Database.Character probeCharacter = NewCharacter(9998, probeEquip);
                probeCharacter.AddEquipExp(probeEquipId, feedExp);
                return (probeEquip.Level, probeEquip.Exp);
            }

            int BaseFeedExp(EquipTable equip)
            {
                return equipBreakThroughTables.FirstOrDefault(breakThrough => breakThrough.EquipId == equip.Id && breakThrough.Times == 0)?.Exp ?? 0;
            }

            EquipData NewEquip(int id, EquipTable table)
            {
                return new EquipData
                {
                    Id = (uint)id,
                    TemplateId = (uint)table.Id,
                    CharacterId = 0,
                    Level = 1,
                    Exp = 0,
                    Breakthrough = 0,
                    ResonanceInfo = [],
                    UnconfirmedResonanceInfo = [],
                    AwakeSlotList = [],
                    IsLock = false,
                    IsRecycle = false
                };
            }

            AscNet.Common.Database.Character NewCharacter(long uid, params EquipData[] equips)
            {
                return new AscNet.Common.Database.Character
                {
                    Uid = uid,
                    Characters = [],
                    Equips = equips.ToList(),
                    Fashions = []
                };
            }

            AscNet.Common.Database.Inventory NewInventory(long uid, params Item[] items)
            {
                return new AscNet.Common.Database.Inventory
                {
                    Uid = uid,
                    Items = items.ToList()
                };
            }

            Session NewSession(AscNet.Common.Database.Character character, AscNet.Common.Database.Inventory inventory)
            {
                Session session = (Session)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Session));
                session.Authenticate(
                    CreateDrawCompatibilityPlayer(character.Uid),
                    character,
                    CreateLoginAccountCompatibilityStage(character.Uid),
                    inventory);
                return session;
            }

            object NewOperationInfo(IReadOnlyList<int>? equipIds, IReadOnlyList<int>? itemIds, IReadOnlyList<int>? itemCounts)
            {
                object operationInfo = Activator.CreateInstance(operationInfoType)
                    ?? throw new InvalidDataException("EquipOneKeyFeedRequestHandler behavior: expected operation info to have a public parameterless constructor.");
                if (equipIds is null)
                    SetRequiredMemberValue(operationInfo, "UseEquipIdList", null);
                else
                    SetRequiredIntegerList(operationInfo, "UseEquipIdList", equipIds);
                if (itemIds is null)
                    SetRequiredMemberValue(operationInfo, "UseItemIdList", null);
                else
                    SetRequiredIntegerList(operationInfo, "UseItemIdList", itemIds);
                SetRequiredIntegerMember(operationInfo, "OperationType", 1);
                if (itemCounts is null)
                    SetRequiredMemberValue(operationInfo, "UseItemCountList", null);
                else
                    SetRequiredIntegerList(operationInfo, "UseItemCountList", itemCounts);
                return operationInfo;
            }
        }

        private static object MessagePackRoundTrip(Type type, object value)
        {
            byte[] serialized = MessagePackSerialize(type, value);
            return MessagePackDeserialize(type, serialized)
                ?? throw new InvalidDataException($"{type.FullName} MessagePack round-trip deserialized as nil.");
        }

        private static byte[] MessagePackSerialize(Type type, object value)
        {
            MethodInfo serialize = RequiredMessagePackMethod(
                nameof(MessagePackSerializer.Serialize),
                method => method.ReturnType == typeof(byte[])
                    && method.GetParameters() is { Length: > 0 } parameters
                    && parameters[0].ParameterType.IsGenericParameter);
            object? serialized = InvokeMessagePackGenericMethod(serialize, type, value);
            return serialized as byte[]
                ?? throw new InvalidDataException($"{type.FullName} MessagePack serialize did not return bytes.");
        }

        private static object? MessagePackDeserialize(Type type, byte[] bytes)
        {
            MethodInfo deserialize = RequiredMessagePackMethod(
                nameof(MessagePackSerializer.Deserialize),
                method => method.ReturnType.IsGenericParameter
                    && method.GetParameters() is { Length: > 0 } parameters
                    && (parameters[0].ParameterType == typeof(byte[])
                        || parameters[0].ParameterType == typeof(ReadOnlyMemory<byte>)));
            ParameterInfo firstParameter = deserialize.GetParameters()[0];
            object firstArgument = firstParameter.ParameterType == typeof(ReadOnlyMemory<byte>)
                ? new ReadOnlyMemory<byte>(bytes)
                : bytes;
            return InvokeMessagePackGenericMethod(deserialize, type, firstArgument);
        }

        private static MethodInfo RequiredMessagePackMethod(string name, Func<MethodInfo, bool> predicate)
        {
            MethodInfo[] matches = typeof(MessagePackSerializer)
                .GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Where(method => method.Name == name
                    && method.IsGenericMethodDefinition
                    && method.GetGenericArguments().Length == 1
                    && predicate(method))
                .ToArray();

            if (matches.Length == 0)
                throw new MissingMethodException(typeof(MessagePackSerializer).FullName, name);

            return matches
                .OrderBy(method => method.GetParameters().Length)
                .ThenBy(method => method.GetParameters()[0].ParameterType == typeof(byte[]) ? 0 : 1)
                .First();
        }

        private static object? InvokeMessagePackGenericMethod(MethodInfo genericMethodDefinition, Type genericArgument, object firstArgument)
        {
            MethodInfo closedMethod = genericMethodDefinition.MakeGenericMethod(genericArgument);
            ParameterInfo[] parameters = closedMethod.GetParameters();
            object?[] arguments = new object?[parameters.Length];
            arguments[0] = firstArgument;
            for (int index = 1; index < parameters.Length; index++)
                arguments[index] = OptionalParameterValue(parameters[index]);

            return closedMethod.Invoke(null, arguments);
        }

        private static object? OptionalParameterValue(ParameterInfo parameter)
        {
            if (parameter.HasDefaultValue && parameter.DefaultValue is not DBNull)
                return parameter.DefaultValue;
            if (parameter.ParameterType == typeof(System.Threading.CancellationToken))
                return default(System.Threading.CancellationToken);
            return parameter.ParameterType.IsValueType ? Activator.CreateInstance(parameter.ParameterType) : null;
        }

        private static void SetRequiredIntegerMember(object target, string memberName, int value)
        {
            MemberInfo member = RequiredDataMember(target.GetType(), memberName);
            SetRequiredMemberValue(target, member, ConvertIntegerForType(MemberValueType(member), value));
        }

        private static int GetRequiredIntegerMember(object target, string memberName)
        {
            object? value = GetRequiredMemberValue(target, memberName);
            if (value is null)
                throw new InvalidDataException($"{target.GetType().FullName}.{memberName}: expected an integer, got nil.");
            return Convert.ToInt32(value);
        }

        private static bool GetRequiredBooleanMember(object target, string memberName)
        {
            object? value = GetRequiredMemberValue(target, memberName);
            if (value is null)
                throw new InvalidDataException($"{target.GetType().FullName}.{memberName}: expected a boolean, got nil.");
            if (value is bool boolean)
                return boolean;
            throw new InvalidDataException($"{target.GetType().FullName}.{memberName}: expected a boolean, got {value.GetType().FullName}.");
        }

        private static void SetFirstAvailableIntegerList(object target, IReadOnlyList<string> memberNames, IReadOnlyList<int> values, string name)
        {
            foreach (string memberName in memberNames)
            {
                MemberInfo? member = OptionalDataMember(target.GetType(), memberName);
                if (member is null)
                    continue;

                object list = CreateIntegerList(MemberValueType(member), values, $"{target.GetType().FullName}.{memberName}");
                SetRequiredMemberValue(target, member, list);
                return;
            }

            throw new MissingMemberException(target.GetType().FullName, string.Join("|", memberNames));
        }

        private static List<object> GetRequiredObjectListMember(object target, IReadOnlyList<string> memberNames, string name)
        {
            object? value = GetFirstAvailableMemberValue(target, memberNames);
            return ReadObjectList(value, name);
        }

        private static object? GetFirstAvailableMemberValue(object target, IReadOnlyList<string> memberNames)
        {
            foreach (string memberName in memberNames)
            {
                MemberInfo? member = OptionalDataMember(target.GetType(), memberName);
                if (member is not null)
                    return GetRequiredMemberValue(target, member);
            }

            throw new MissingMemberException(target.GetType().FullName, string.Join("|", memberNames));
        }


        private static void SetRequiredIntegerList(object target, string memberName, IReadOnlyList<int> values)
        {
            MemberInfo member = RequiredDataMember(target.GetType(), memberName);
            object list = CreateIntegerList(MemberValueType(member), values, $"{target.GetType().FullName}.{memberName}");
            SetRequiredMemberValue(target, member, list);
        }

        private static IReadOnlyList<long> GetRequiredIntegerList(object target, string memberName)
        {
            object? value = GetRequiredMemberValue(target, memberName);
            if (value is null)
                throw new InvalidDataException($"{target.GetType().FullName}.{memberName}: expected a list, got nil.");
            return ReadIntegerList(value, $"{target.GetType().FullName}.{memberName}");
        }

        private static void AssertIntegerList(IReadOnlyList<long> expected, IReadOnlyList<long> actual, string name)
        {
            AssertEqual(expected.Count, actual.Count, $"{name} count");
            for (int index = 0; index < expected.Count; index++)
                AssertEqual(expected[index], actual[index], $"{name}[{index}]");
        }

        private static void AssertIntegerSetContainsAll(IReadOnlyList<long> expectedIds, IReadOnlyList<long> actualIds, string name)
        {
            HashSet<long> actualDistinctIds = actualIds.ToHashSet();
            foreach (long expectedId in expectedIds)
            {
                if (!actualDistinctIds.Contains(expectedId))
                    throw new InvalidDataException($"{name}: missing id {expectedId}.");
            }
        }

        private static void AssertRetroFestivalTimeLimitControlsPresent(IReadOnlyList<TimeLimitCtrlConfigList>? actual, string name)
        {
            if (actual is null)
                throw new InvalidDataException($"{name}: expected Retro/Festival controls for FestivalInfos {string.Join(", ", ExpectedRetroFestivalInfoIds)}, got nil.");
            if (actual.Count == 0)
                throw new InvalidDataException($"{name}: expected Retro/Festival controls for FestivalInfos {string.Join(", ", ExpectedRetroFestivalInfoIds)}, got an empty list.");

            Dictionary<long, TimeLimitCtrlConfigList> actualById = actual
                .GroupBy(timeLimit => timeLimit.Id)
                .ToDictionary(group => group.Key, group => group.First());
            foreach (long expectedId in ExpectedRetroFestivalInfoIds)
            {
                if (!actualById.ContainsKey(expectedId))
                    throw new InvalidDataException($"{name}: missing Retro/Festival control id {expectedId}; client UI falls back to 01.01-01.01 when FestivalInfo ids have no matching TimeLimitCtrlConfigList entry.");
            }

            foreach ((long id, long startTime, long endTime) in ExpectedRetroFestivalDisplayTimeLimitControls)
            {
                TimeLimitCtrlConfigList actualTimeLimit = actualById[id];
                AssertEqual(startTime, actualTimeLimit.StartTime, $"{name} id {id} StartTime");
                AssertEqual(endTime, actualTimeLimit.EndTime, $"{name} id {id} EndTime");
                if (actualTimeLimit.StartTime <= 0 || actualTimeLimit.EndTime <= 0)
                    throw new InvalidDataException($"{name}: Retro/Festival control id {id} must use non-zero retail display timestamps, got StartTime={actualTimeLimit.StartTime}, EndTime={actualTimeLimit.EndTime}.");
            }

            TimeLimitCtrlConfigList ongoingTimeLimit = actualById[ExpectedRetroFestivalOngoingTimeLimitControlId];
            AssertEqual(ExpectedRetroFestivalOngoingStartTime, ongoingTimeLimit.StartTime, $"{name} id {ExpectedRetroFestivalOngoingTimeLimitControlId} StartTime");
            if (ongoingTimeLimit.StartTime <= 0)
                throw new InvalidDataException($"{name}: Retro/Festival control id {ExpectedRetroFestivalOngoingTimeLimitControlId} must use a non-zero retail StartTime, got {ongoingTimeLimit.StartTime}.");
        }

        private static void AssertIntegerDictionary(IReadOnlyDictionary<int, int> expected, IReadOnlyDictionary<int, int> actual, string name)
        {
            AssertEqual(expected.Count, actual.Count, $"{name} count");
            foreach (KeyValuePair<int, int> entry in expected.OrderBy(entry => entry.Key))
            {
                if (!actual.TryGetValue(entry.Key, out int actualValue))
                    throw new InvalidDataException($"{name}: missing key {entry.Key}.");
                AssertEqual(entry.Value, actualValue, $"{name}[{entry.Key}]");
            }
        }

        private static void AssertStringDictionary(IReadOnlyDictionary<int, string> expected, IReadOnlyDictionary<int, string> actual, string name)
        {
            AssertEqual(expected.Count, actual.Count, $"{name} count");
            foreach (KeyValuePair<int, string> entry in expected.OrderBy(entry => entry.Key))
            {
                if (!actual.TryGetValue(entry.Key, out string? actualValue))
                    throw new InvalidDataException($"{name}: missing key {entry.Key}.");
                AssertEqual(entry.Value, actualValue, $"{name}[{entry.Key}]");
            }
        }

        private static void AssertRetailDrawInfoArt(
            DrawInfo drawInfo,
            int expectedId,
            int expectedGroupId,
            string expectedBanner,
            IReadOnlyDictionary<int, string> expectedResources,
            IReadOnlyDictionary<int, int> expectedResourceIds,
            IReadOnlyList<long> expectedPurchaseUiType,
            int expectedGroupSubType,
            string name)
        {
            AssertEqual(expectedId, drawInfo.Id, $"{name} Id");
            AssertEqual(expectedGroupId, drawInfo.GroupId, $"{name} GroupId");
            AssertEqual(expectedBanner, drawInfo.Banner, $"{name} Banner");
            AssertStringDictionary(expectedResources, drawInfo.Resources, $"{name} Resources");
            AssertIntegerDictionary(expectedResourceIds, drawInfo.ResourceIds, $"{name} ResourceIds");
            AssertIntegerList([1, 10], drawInfo.BtnDrawCount.Select(count => (long)count).ToArray(), $"{name} BtnDrawCount");
            AssertIntegerList(expectedPurchaseUiType, drawInfo.PurchaseUiType.Select(uiType => (long)uiType).ToArray(), $"{name} PurchaseUiType");
            AssertEqual(0, drawInfo.UpGoodsId, $"{name} UpGoodsId");
            AssertEqual(expectedGroupSubType, drawInfo.GroupSubType, $"{name} GroupSubType");
        }

        private static DrawGetDrawInfoListResponse ReadDrawInfoListForGroup(int groupId, int packetId, long playerId, string harnessName)
        {
            DrawGetDrawInfoListRequest request = new()
            {
                GroupId = groupId
            };

            using LoopbackSessionHarness harness = new(
                CreateDrawCompatibilityCharacter(playerId),
                CreateDrawCompatibilityPlayer(playerId),
                CreateDrawCompatibilityInventory(playerId, []),
                harnessName);
            InvokeRegisteredRequestHandler("DrawGetDrawInfoListRequest", harness.Session, packetId, request);
            return ReadResponsePayload<DrawGetDrawInfoListResponse>(
                harness,
                packetId,
                nameof(DrawGetDrawInfoListResponse),
                $"{harnessName} response");
        }

        private static void AssertRequiredMemberNull(object target, string memberName, string name)
        {
            if (GetRequiredMemberValue(target, memberName) is not null)
                throw new InvalidDataException($"{name}: expected nil.");
        }

        private static object CreateIntegerList(Type listType, IReadOnlyList<int> values, string name)
        {
            Type elementType = RequiredIntegerListElementType(listType, name);
            System.Collections.IList list = CreateListInstance(listType, name);
            foreach (int value in values)
                list.Add(ConvertIntegerForType(elementType, value));
            return list;
        }

        private static IReadOnlyList<long> ReadIntegerList(object value, string name)
        {
            if (value is not System.Collections.IEnumerable values || value is string)
                throw new InvalidDataException($"{name}: expected a list.");

            List<long> result = new();
            foreach (object? item in values)
            {
                if (item is null)
                    throw new InvalidDataException($"{name}: expected integer entries, got nil.");
                result.Add(Convert.ToInt64(item));
            }

            return result;
        }

        private static System.Collections.IList CreateListInstance(Type listType, string name)
        {
            Type elementType = RequiredListElementType(listType, name);
            Type concreteListType = typeof(List<>).MakeGenericType(elementType);
            if (!listType.IsAssignableFrom(concreteListType))
                throw new InvalidDataException($"{name}: expected a list type assignable from {concreteListType.FullName}, got {listType.FullName}.");

            return (System.Collections.IList)(Activator.CreateInstance(concreteListType)
                ?? throw new InvalidDataException($"{name}: expected to construct {concreteListType.FullName}."));
        }

        private static Type RequiredIntegerListElementType(Type listType, string name)
        {
            Type elementType = RequiredListElementType(listType, name);
            if (elementType != typeof(int)
                && elementType != typeof(uint)
                && elementType != typeof(long)
                && elementType != typeof(ulong))
                throw new InvalidDataException($"{name}: expected an integer list, got {listType.FullName}.");
            return elementType;
        }

        private static Type RequiredListElementType(Type listType, string name)
        {
            if (listType.IsGenericType && listType.GetGenericArguments().Length == 1)
                return listType.GetGenericArguments()[0];

            Type? enumerableInterface = listType.GetInterfaces()
                .FirstOrDefault(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IEnumerable<>));
            if (enumerableInterface is not null)
                return enumerableInterface.GetGenericArguments()[0];

            throw new InvalidDataException($"{name}: expected a generic list type, got {listType.FullName}.");
        }

        private static object ConvertIntegerForType(Type targetType, int value)
        {
            Type? nullableTargetType = Nullable.GetUnderlyingType(targetType);
            if (nullableTargetType is not null)
                return ConvertIntegerForType(nullableTargetType, value);

            if (targetType == typeof(int))
                return value;
            if (targetType == typeof(uint))
                return (uint)value;
            if (targetType == typeof(long))
                return (long)value;
            if (targetType == typeof(ulong))
                return (ulong)value;

            throw new InvalidDataException($"Expected integer field or list element type, got {targetType.FullName}.");
        }

        private static void AssertObjectListEmpty(object? value, string name)
        {
            List<object> list = ReadObjectList(value, name);
            if (list.Count != 0)
                throw new InvalidDataException($"{name}: expected an empty list, got {list.Count} entries.");
        }

        private static List<object> ReadObjectList(object? value, string name)
        {
            if (value is null)
                throw new InvalidDataException($"{name}: expected a list, got nil.");
            if (value is not System.Collections.IEnumerable values || value is string)
                throw new InvalidDataException($"{name}: expected a list.");

            List<object> result = new();
            foreach (object? item in values)
            {
                if (item is null)
                    throw new InvalidDataException($"{name}: expected non-nil entries.");
                result.Add(item);
            }

            return result;
        }

        private static PartnerData ReadFightPartner(object npcValue, string name)
        {
            System.Collections.IDictionary npc = RequiredDynamicMap(npcValue, $"{name} NpcData");
            System.Collections.IDictionary partner = RequiredDynamicMap(
                RequiredDynamicValue(npc, "Partner", $"{name} NpcData"),
                $"{name} NpcData.Partner");
            return new PartnerData
            {
                Id = RequiredDynamicInteger(partner, "Id", $"{name} Partner"),
                TemplateId = RequiredDynamicInteger(partner, "TemplateId", $"{name} Partner"),
                CharacterId = RequiredDynamicInteger(partner, "CharacterId", $"{name} Partner")
            };
        }

        private static void AssertFightPartnerAbsent(object npcValue, string name)
        {
            System.Collections.IDictionary npc = RequiredDynamicMap(npcValue, $"{name} NpcData");
            if (!npc.Contains("Partner"))
                throw new InvalidDataException($"{name} NpcData: expected explicit Partner field.");
            if (npc["Partner"] is not null)
                throw new InvalidDataException($"{name} NpcData.Partner: expected nil.");
        }

        private static System.Collections.IDictionary RequiredDynamicMap(object? value, string name)
        {
            if (value is System.Collections.IDictionary map)
                return map;

            string actualType = value?.GetType().FullName ?? "nil";
            throw new InvalidDataException($"{name}: expected a dynamic map, got {actualType}.");
        }

        private static object RequiredDynamicValue(System.Collections.IDictionary map, string key, string name)
        {
            if (!map.Contains(key))
                throw new InvalidDataException($"{name}: expected dynamic field {key}.");

            return map[key] ?? throw new InvalidDataException($"{name}.{key}: expected non-nil value.");
        }

        private static int RequiredDynamicInteger(System.Collections.IDictionary map, string key, string name)
        {
            return Convert.ToInt32(RequiredDynamicValue(map, key, name));
        }

        private static bool RequiredDynamicBoolean(System.Collections.IDictionary map, string key, string name)
        {
            object value = RequiredDynamicValue(map, key, name);
            if (value is bool boolean)
                return boolean;

            throw new InvalidDataException($"{name}.{key}: expected a boolean, got {value.GetType().FullName}.");
        }

        private static List<object> RequiredDynamicObjectList(System.Collections.IDictionary map, string key, string name)
        {
            return ReadObjectList(RequiredDynamicValue(map, key, name), name);
        }

        private static MemberInfo? OptionalDataMember(Type type, string memberName)
        {
            MemberInfo[] members = type.GetMember(memberName, BindingFlags.Instance | BindingFlags.Public)
                .Where(member => member is FieldInfo || member is PropertyInfo { GetMethod: not null })
                .ToArray();

            return members.Length switch
            {
                0 => null,
                1 => members[0],
                _ => throw new AmbiguousMatchException($"{type.FullName}.{memberName} matched {members.Length} members.")
            };
        }

        private static MemberInfo RequiredDataMember(Type type, string memberName)
        {
            MemberInfo[] members = type.GetMember(memberName, BindingFlags.Instance | BindingFlags.Public)
                .Where(member => member is FieldInfo || member is PropertyInfo { GetMethod: not null })
                .ToArray();

            return members.Length switch
            {
                1 => members[0],
                0 => throw new MissingMemberException(type.FullName, memberName),
                _ => throw new AmbiguousMatchException($"{type.FullName}.{memberName} matched {members.Length} members.")
            };
        }

        private static Type MemberValueType(MemberInfo member)
        {
            return member switch
            {
                FieldInfo field => field.FieldType,
                PropertyInfo property => property.PropertyType,
                _ => throw new InvalidDataException($"{member.DeclaringType?.FullName}.{member.Name}: expected a field or property.")
            };
        }

        private static object? GetRequiredMemberValue(object target, string memberName)
        {
            return GetRequiredMemberValue(target, RequiredDataMember(target.GetType(), memberName));
        }

        private static object? GetRequiredMemberValue(object target, MemberInfo member)
        {
            return member switch
            {
                FieldInfo field => field.GetValue(target),
                PropertyInfo property => property.GetValue(target),
                _ => throw new InvalidDataException($"{member.DeclaringType?.FullName}.{member.Name}: expected a field or property.")
            };
        }

        private static void SetRequiredMemberValue(object target, string memberName, object? value)
        {
            SetRequiredMemberValue(target, RequiredDataMember(target.GetType(), memberName), value);
        }

        private static void SetRequiredMemberValue(object target, MemberInfo member, object? value)
        {
            switch (member)
            {
                case FieldInfo field:
                    field.SetValue(target, value);
                    break;
                case PropertyInfo { SetMethod: not null } property:
                    property.SetValue(target, value);
                    break;
                case PropertyInfo property:
                    throw new MissingMethodException(property.DeclaringType?.FullName, $"set_{property.Name}");
                default:
                    throw new InvalidDataException($"{member.DeclaringType?.FullName}.{member.Name}: expected a field or property.");
            }
        }


        private static void AssertNotifyEquipDataListHasNoPhantomCleanupPayload(string name)
        {
            _ = RequiredIntegerListElementType(MemberValueType(RequiredDataMember(typeof(NotifyEquipDataList), "DeletedEquipIdList")), $"{name} DeletedEquipIdList");

            Type? autoRecycleNotify = typeof(NotifyEquipDataList).Assembly.GetType("AscNet.Common.MsgPack.NotifyEquipAutoRecycleChipList", throwOnError: false);
            if (autoRecycleNotify is not null)
                throw new InvalidDataException($"{name}: expected NotifyEquipAutoRecycleChipList to be absent; equip sync must not depend on an auto-recycle phantom cleanup push.");
        }


        private static void AssertEquipCommandSyncContract(
            Type equipCommandType,
            MethodInfo execute,
            MethodInfo syncHelper,
            MethodInfo sendLoginState,
            FieldInfo commandSession,
            MethodInfo sessionPlayerGetter,
            MethodInfo sessionCharacterSetter,
            MethodInfo playerDataGetter,
            MethodInfo playerDataIdGetter,
            MethodInfo characterFromUid,
            string name)
        {
            AssertEquipCommandAcceptsSyncWithoutTarget(equipCommandType, $"{name} metadata");
            AssertEquipCommandExecuteSyncCallsHelper(execute, syncHelper, $"{name} Execute");
            AssertEquipSyncReloadsCharacterAndResendsLoginState(
                syncHelper,
                sendLoginState,
                commandSession,
                sessionPlayerGetter,
                sessionCharacterSetter,
                playerDataGetter,
                playerDataIdGetter,
                characterFromUid,
                $"{name} reload");
        }

        private static void AssertEquipCommandAcceptsSyncWithoutTarget(Type equipCommandType, string name)
        {
            object? command;
            try
            {
                command = Activator.CreateInstance(
                    equipCommandType,
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    binder: null,
                    args: [null, new[] { "sync" }, true],
                    culture: null);
            }
            catch (TargetInvocationException exception) when (exception.InnerException is ArgumentException)
            {
                throw new InvalidDataException($"{name}: expected 'equip sync' with no target argument to pass command validation.", exception.InnerException);
            }

            if (command is null)
                throw new InvalidDataException($"{name}: expected to construct EquipCommand for 'equip sync'.");
        }

        private static void AssertEquipCommandExecuteSyncCallsHelper(MethodInfo execute, MethodInfo syncHelper, string name)
        {
            List<IlInstruction> instructions = ReadIlInstructions(execute).ToList();
            int syncHelperIndex = FindCallIndex(instructions, syncHelper, startIndex: 0);
            if (syncHelperIndex < 0)
                throw new InvalidDataException($"{name}: expected Execute to call SyncEquipsFromDatabase for the sync operation.");

            if (!HasConditionalBranchGuard(instructions, syncHelperIndex, syncHelperIndex))
                throw new InvalidDataException($"{name}: expected sync reload to be guarded by the sync operation branch.");

            int returnIndex = instructions.FindIndex(syncHelperIndex + 1, instruction => instruction.OpCode.FlowControl == FlowControl.Return);
            if (returnIndex < 0)
                throw new InvalidDataException($"{name}: expected sync path to return immediately after reload.");
        }

        private static void AssertEquipSyncReloadsCharacterAndResendsLoginState(
            MethodInfo method,
            MethodInfo sendLoginState,
            FieldInfo commandSession,
            MethodInfo sessionPlayerGetter,
            MethodInfo sessionCharacterSetter,
            MethodInfo playerDataGetter,
            MethodInfo playerDataIdGetter,
            MethodInfo characterFromUid,
            string name)
        {
            List<IlInstruction> instructions = ReadIlInstructions(method).ToList();
            int characterFromUidIndex = FindCallIndex(instructions, characterFromUid, startIndex: 0);
            if (characterFromUidIndex < 0)
                throw new InvalidDataException($"{name}: expected {method.DeclaringType?.FullName}.{method.Name} to reload Character.FromUid.");
            AssertCharacterFromUidUsesSessionPlayerUid(instructions, characterFromUidIndex, commandSession, sessionPlayerGetter, playerDataGetter, playerDataIdGetter, name);

            int sessionCharacterAssignmentIndex = FindCallIndex(instructions, sessionCharacterSetter, startIndex: characterFromUidIndex + 1);
            if (sessionCharacterAssignmentIndex < 0)
                throw new InvalidDataException($"{name}: expected session.character to be replaced with the reloaded character before login-state resend.");

            int sendLoginStateIndex = FindCallIndex(instructions, sendLoginState, startIndex: sessionCharacterAssignmentIndex + 1);
            if (sendLoginStateIndex < 0)
                throw new InvalidDataException($"{name}: expected sync to resend NotifyLogin state so stock client code reinitializes equipment.");

            MethodInfo sendPush = RequiredGenericMethodDefinition(
                typeof(Session),
                nameof(Session.SendPush),
                BindingFlags.Instance | BindingFlags.Public,
                parameterCount: 1);
            int directPushIndex = FindGenericCallIndex(instructions, sendPush, startIndex: 0);
            if (directPushIndex >= 0)
                throw new InvalidDataException($"{name}: expected sync to refresh only through AccountModule.SendLoginState and not call Session.SendPush directly.");
        }

        private static void AssertCharacterFromUidUsesSessionPlayerUid(
            List<IlInstruction> instructions,
            int characterFromUidIndex,
            FieldInfo commandSession,
            MethodInfo sessionPlayerGetter,
            MethodInfo playerDataGetter,
            MethodInfo playerDataIdGetter,
            string name)
        {
            bool loadedCommandSession = false;
            bool loadedSessionPlayer = false;
            bool loadedPlayerData = false;
            bool loadedPlayerDataId = false;
            int firstCandidate = Math.Max(0, characterFromUidIndex - 12);
            for (int index = firstCandidate; index < characterFromUidIndex; index++)
            {
                if (instructions[index].Operand is FieldInfo loadedField)
                {
                    loadedCommandSession |= FieldsMatch(loadedField, commandSession);
                    continue;
                }

                if (instructions[index].Operand is MethodBase calledMethod)
                {
                    loadedSessionPlayer |= MethodsMatch(calledMethod, sessionPlayerGetter);
                    loadedPlayerData |= MethodsMatch(calledMethod, playerDataGetter);
                    loadedPlayerDataId |= MethodsMatch(calledMethod, playerDataIdGetter);
                }
            }

            if (!loadedCommandSession || !loadedSessionPlayer || !loadedPlayerData || !loadedPlayerDataId)
                throw new InvalidDataException($"{name}: expected Character.FromUid to be called with session.player.PlayerData.Id.");
        }



        private static void AssertLevelUpMaxCapResponsePrecedesInventoryMutation(MethodInfo method, MethodInfo inventoryDo, MethodInfo inventorySave, string name)
        {
            FieldInfo responseCode = typeof(CharacterLevelUpResponse).GetField(nameof(CharacterLevelUpResponse.Code), BindingFlags.Instance | BindingFlags.Public)
                ?? throw new MissingFieldException(typeof(CharacterLevelUpResponse).FullName, nameof(CharacterLevelUpResponse.Code));
            MethodInfo sendResponse = RequiredGenericMethodDefinition(
                typeof(Session),
                nameof(Session.SendResponse),
                BindingFlags.Instance | BindingFlags.Public,
                parameterCount: 2);

            List<IlInstruction> instructions = ReadIlInstructions(method).ToList();
            int maxLevelCodeIndex = FindFieldAssignmentIndex(instructions, responseCode, expectedValue: 20009014);
            if (maxLevelCodeIndex < 0)
                throw new InvalidDataException($"{name}: expected {method.DeclaringType?.FullName}.{method.Name} to assign CharacterLevelUpResponse.Code = 20009014.");

            int maxLevelResponseIndex = FindGenericCallIndex(instructions, sendResponse, typeof(CharacterLevelUpResponse), startIndex: maxLevelCodeIndex + 1);
            if (maxLevelResponseIndex < 0)
                throw new InvalidDataException($"{name}: expected CharacterLevelUpResponse.Code = 20009014 to feed Session.SendResponse<CharacterLevelUpResponse>.");

            if (!HasConditionalBranchGuard(instructions, maxLevelCodeIndex, maxLevelResponseIndex))
                throw new InvalidDataException($"{name}: expected CharacterLevelUpResponse.Code = 20009014 to be reached through a conditional commandant-cap branch.");

            int firstInventoryMutationIndex = FindFirstInventoryMutationIndex(instructions, inventoryDo, inventorySave);
            if (firstInventoryMutationIndex < 0)
                throw new InvalidDataException($"{name}: expected the success path to consume inventory or save inventory changes.");

            if (firstInventoryMutationIndex <= maxLevelResponseIndex)
                throw new InvalidDataException($"{name}: expected the max-level response to be sent before inventory consumption/save.");

            if (!PathExits(instructions, maxLevelResponseIndex + 1))
                throw new InvalidDataException($"{name}: expected the max-level response path to exit before reaching inventory consumption/save.");
        }

        private static void AssertLevelUpTemplateErrorsPrecedeInventoryMutation(MethodInfo method, MethodInfo inventoryDo, MethodInfo inventorySave, string name)
        {
            FieldInfo responseCode = typeof(CharacterLevelUpResponse).GetField(nameof(CharacterLevelUpResponse.Code), BindingFlags.Instance | BindingFlags.Public)
                ?? throw new MissingFieldException(typeof(CharacterLevelUpResponse).FullName, nameof(CharacterLevelUpResponse.Code));
            MethodInfo sendResponse = RequiredGenericMethodDefinition(
                typeof(Session),
                nameof(Session.SendResponse),
                BindingFlags.Instance | BindingFlags.Public,
                parameterCount: 2);

            List<IlInstruction> instructions = ReadIlInstructions(method).ToList();
            int firstInventoryMutationIndex = FindFirstInventoryMutationIndex(instructions, inventoryDo, inventorySave);
            if (firstInventoryMutationIndex < 0)
                throw new InvalidDataException($"{name}: expected the success path to consume inventory or save inventory changes.");

            List<int> templateErrorCodeIndices = [];
            for (int index = 0; index < instructions.Count; index++)
            {
                if (instructions[index].OpCode != OpCodes.Stfld
                    || instructions[index].Operand is not FieldInfo assignedField
                    || !FieldsMatch(assignedField, responseCode))
                {
                    continue;
                }

                for (int previousIndex = index - 1; previousIndex >= 0 && previousIndex >= index - 6; previousIndex--)
                {
                    if (LdcI4Value(instructions[previousIndex]) == 20009002)
                    {
                        templateErrorCodeIndices.Add(index);
                        break;
                    }
                }
            }

            if (templateErrorCodeIndices.Count < 3)
                throw new InvalidDataException($"{name}: expected missing-curve, missing-current-row, and missing-next-row responses with code 20009002.");

            foreach (int codeIndex in templateErrorCodeIndices)
            {
                int responseIndex = FindGenericCallIndex(instructions, sendResponse, typeof(CharacterLevelUpResponse), startIndex: codeIndex + 1);
                if (responseIndex < 0 || responseIndex >= firstInventoryMutationIndex)
                    throw new InvalidDataException($"{name}: expected every 20009002 response before inventory consumption/save.");
                if (!PathExits(instructions, responseIndex + 1))
                    throw new InvalidDataException($"{name}: expected every 20009002 response path to exit before inventory consumption/save.");
            }
        }

        private static bool InstructionWindowHasConstant(List<IlInstruction> instructions, int expectedValue, int endIndex, int maxInstructionsBack)
        {
            int firstIndex = Math.Max(0, endIndex - maxInstructionsBack);
            for (int index = firstIndex; index < endIndex; index++)
            {
                if (LdcI4Value(instructions[index]) == expectedValue)
                    return true;
            }

            return false;
        }

        private static int FindCallIndex(List<IlInstruction> instructions, MethodInfo target, int startIndex)
        {
            for (int index = startIndex; index < instructions.Count; index++)
            {
                if (instructions[index].Operand is MethodBase calledMethod && MethodsMatch(calledMethod, target))
                    return index;
            }

            return -1;
        }

        private static int FindMethodCallWithRecentConstants(List<IlInstruction> instructions, MethodInfo target, params int[] expectedValues)
        {
            for (int index = 0; index < instructions.Count; index++)
            {
                if (instructions[index].Operand is not MethodBase calledMethod || !MethodsMatch(calledMethod, target))
                    continue;

                bool foundAllValues = true;
                foreach (int expectedValue in expectedValues)
                {
                    if (!InstructionWindowHasConstant(instructions, expectedValue, index, maxInstructionsBack: 12))
                    {
                        foundAllValues = false;
                        break;
                    }
                }

                if (foundAllValues)
                    return index;
            }

            return -1;
        }

        private static int FindFieldAssignmentIndex(List<IlInstruction> instructions, FieldInfo field, int startIndex, int endIndex)
        {
            int firstIndex = Math.Max(0, startIndex);
            int lastIndex = Math.Min(instructions.Count - 1, endIndex);
            for (int index = firstIndex; index <= lastIndex; index++)
            {
                IlInstruction instruction = instructions[index];
                if (instruction.OpCode == OpCodes.Stfld
                    && instruction.Operand is FieldInfo assignedField
                    && FieldsMatch(assignedField, field))
                    return index;
            }

            return -1;
        }

        private static int FindFieldAssignmentIndex(List<IlInstruction> instructions, FieldInfo field, int expectedValue)
        {
            for (int index = 0; index < instructions.Count; index++)
            {
                IlInstruction instruction = instructions[index];
                if (instruction.OpCode != OpCodes.Stfld || instruction.Operand is not FieldInfo assignedField || !FieldsMatch(assignedField, field))
                    continue;

                for (int previousIndex = index - 1; previousIndex >= 0 && previousIndex >= index - 6; previousIndex--)
                {
                    if (LdcI4Value(instructions[previousIndex]) == expectedValue)
                        return index;
                }
            }

            return -1;
        }

        private static int FindGenericCallIndex(List<IlInstruction> instructions, MethodInfo genericMethodDefinition, Type genericArgument, int startIndex)
        {
            for (int index = startIndex; index < instructions.Count; index++)
            {
                if (instructions[index].Operand is MethodBase calledMethod && GenericMethodsMatch(calledMethod, genericMethodDefinition, genericArgument))
                    return index;
            }

            return -1;
        }

        private static int FindGenericCallIndex(List<IlInstruction> instructions, MethodInfo genericMethodDefinition, int startIndex)
        {
            for (int index = startIndex; index < instructions.Count; index++)
            {
                if (instructions[index].Operand is not MethodInfo calledMethod || !calledMethod.IsGenericMethod)
                    continue;

                MethodInfo calledDefinition = calledMethod.IsGenericMethodDefinition
                    ? calledMethod
                    : calledMethod.GetGenericMethodDefinition();
                if (MethodsMatch(calledDefinition, genericMethodDefinition))
                    return index;
            }

            return -1;
        }

        private static int FindGenericMethodCallByNameIndex(List<IlInstruction> instructions, Type declaringType, string methodName, Type genericArgument, int startIndex)
        {
            for (int index = startIndex; index < instructions.Count; index++)
            {
                if (instructions[index].Operand is not MethodInfo calledMethod || !calledMethod.IsGenericMethod || calledMethod.Name != methodName)
                    continue;

                Type? candidateDeclaringType = calledMethod.DeclaringType;
                if (candidateDeclaringType is null || candidateDeclaringType != declaringType)
                    continue;

                Type[] genericArguments = calledMethod.GetGenericArguments();
                if (genericArguments.Length == 1 && genericArguments[0] == genericArgument)
                    return index;
            }

            return -1;
        }

        private static int FindFirstInventoryMutationIndex(List<IlInstruction> instructions, MethodInfo inventoryDo, MethodInfo inventorySave)
        {
            for (int index = 0; index < instructions.Count; index++)
            {
                if (instructions[index].Operand is not MethodInfo calledMethod)
                    continue;

                if (MethodsMatch(calledMethod, inventoryDo)
                    || MethodsMatch(calledMethod, inventorySave)
                    || CallsTargetTransitively(calledMethod, inventorySave, []))
                    return index;
            }

            return -1;
        }

        private static bool HasConditionalBranchGuard(List<IlInstruction> instructions, int guardedStartIndex, int guardedEndIndex)
        {
            const int maxInstructionsToInspect = 16;
            int firstCandidateIndex = Math.Max(0, guardedStartIndex - maxInstructionsToInspect);
            int guardedStartOffset = instructions[guardedStartIndex].Offset;
            int guardedEndOffset = instructions[guardedEndIndex].Offset;

            for (int index = guardedStartIndex - 1; index >= firstCandidateIndex; index--)
            {
                IlInstruction instruction = instructions[index];
                if (instruction.OpCode.FlowControl != FlowControl.Cond_Branch || instruction.Operand is not int targetOffset)
                    continue;

                if ((targetOffset >= guardedStartOffset && targetOffset <= guardedEndOffset) || targetOffset > guardedEndOffset)
                    return true;
            }

            return false;
        }

        private static bool PathExits(List<IlInstruction> instructions, int startIndex)
        {
            IlInstruction? nextMeaningfulInstruction = NextMeaningfulInstruction(instructions, startIndex);
            if (nextMeaningfulInstruction is null)
                return false;
            if (nextMeaningfulInstruction.Value.OpCode.FlowControl == FlowControl.Return)
                return true;
            if (nextMeaningfulInstruction.Value.OpCode.FlowControl != FlowControl.Branch || nextMeaningfulInstruction.Value.Operand is not int targetOffset)
                return false;

            int targetIndex = instructions.FindIndex(instruction => instruction.Offset == targetOffset);
            if (targetIndex < 0)
                return false;

            IlInstruction? branchTargetInstruction = NextMeaningfulInstruction(instructions, targetIndex);
            return branchTargetInstruction?.OpCode.FlowControl == FlowControl.Return;
        }

        private static IlInstruction? NextMeaningfulInstruction(List<IlInstruction> instructions, int startIndex)
        {
            for (int index = startIndex; index < instructions.Count; index++)
            {
                if (instructions[index].OpCode != OpCodes.Nop)
                    return instructions[index];
            }

            return null;
        }

        private static IEnumerable<IlInstruction> ReadIlInstructions(MethodInfo method)
        {
            byte[] il = method.GetMethodBody()?.GetILAsByteArray()
                ?? throw new InvalidDataException($"{method.DeclaringType?.FullName}.{method.Name}: method body is unavailable.");
            Module module = method.Module;
            Type[] typeArguments = method.DeclaringType?.GetGenericArguments() ?? Type.EmptyTypes;
            Type[] methodArguments = method.GetGenericArguments();

            for (int offset = 0; offset < il.Length;)
            {
                int instructionOffset = offset;
                OpCode opCode = ReadOpCode(il, ref offset);
                object? operand = ReadOperand(il, ref offset, opCode, module, typeArguments, methodArguments);
                yield return new IlInstruction(instructionOffset, opCode, operand);
            }
        }

        private static object? ReadOperand(byte[] il, ref int offset, OpCode opCode, Module module, Type[] typeArguments, Type[] methodArguments)
        {
            int operandOffset = offset;
            switch (opCode.OperandType)
            {
                case OperandType.InlineNone:
                    return null;
                case OperandType.ShortInlineI:
                    offset += 1;
                    return (int)(sbyte)il[operandOffset];
                case OperandType.InlineI:
                    offset += 4;
                    return BitConverter.ToInt32(il, operandOffset);
                case OperandType.ShortInlineR:
                    offset += 4;
                    return BitConverter.ToSingle(il, operandOffset);
                case OperandType.InlineR:
                    offset += 8;
                    return BitConverter.ToDouble(il, operandOffset);
                case OperandType.ShortInlineVar:
                    offset += 1;
                    return (int)il[operandOffset];
                case OperandType.InlineVar:
                    offset += 2;
                    return BitConverter.ToUInt16(il, operandOffset);
                case OperandType.ShortInlineBrTarget:
                    offset += 1;
                    return offset + (sbyte)il[operandOffset];
                case OperandType.InlineBrTarget:
                    offset += 4;
                    return offset + BitConverter.ToInt32(il, operandOffset);
                case OperandType.InlineSwitch:
                    int switchCount = BitConverter.ToInt32(il, operandOffset);
                    offset += 4;
                    int[] switchTargets = new int[switchCount];
                    int switchBaseOffset = offset + (switchCount * 4);
                    for (int targetIndex = 0; targetIndex < switchCount; targetIndex++)
                    {
                        switchTargets[targetIndex] = switchBaseOffset + BitConverter.ToInt32(il, offset);
                        offset += 4;
                    }
                    return switchTargets;
                case OperandType.InlineMethod:
                    offset += 4;
                    return ResolveToken(module, BitConverter.ToInt32(il, operandOffset), typeArguments, methodArguments);
                case OperandType.InlineField:
                    offset += 4;
                    return ResolveField(module, BitConverter.ToInt32(il, operandOffset), typeArguments, methodArguments);
                default:
                    offset += OperandSize(opCode.OperandType, il, operandOffset);
                    return null;
            }
        }

        private static MemberInfo? ResolveToken(Module module, int metadataToken, Type[] typeArguments, Type[] methodArguments)
        {
            try
            {
                return module.ResolveMethod(metadataToken, typeArguments, methodArguments);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        private static FieldInfo? ResolveField(Module module, int metadataToken, Type[] typeArguments, Type[] methodArguments)
        {
            try
            {
                return module.ResolveField(metadataToken, typeArguments, methodArguments);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        private static int? LdcI4Value(IlInstruction instruction)
        {
            if (instruction.OpCode == OpCodes.Ldc_I4_M1)
                return -1;
            if (instruction.OpCode == OpCodes.Ldc_I4_0)
                return 0;
            if (instruction.OpCode == OpCodes.Ldc_I4_1)
                return 1;
            if (instruction.OpCode == OpCodes.Ldc_I4_2)
                return 2;
            if (instruction.OpCode == OpCodes.Ldc_I4_3)
                return 3;
            if (instruction.OpCode == OpCodes.Ldc_I4_4)
                return 4;
            if (instruction.OpCode == OpCodes.Ldc_I4_5)
                return 5;
            if (instruction.OpCode == OpCodes.Ldc_I4_6)
                return 6;
            if (instruction.OpCode == OpCodes.Ldc_I4_7)
                return 7;
            if (instruction.OpCode == OpCodes.Ldc_I4_8)
                return 8;
            if (instruction.OpCode is { } opCode && (opCode == OpCodes.Ldc_I4 || opCode == OpCodes.Ldc_I4_S) && instruction.Operand is int value)
                return value;

            return null;
        }

        private static double? LdcR8Value(IlInstruction instruction)
        {
            if (instruction.OpCode == OpCodes.Ldc_R8 && instruction.Operand is double doubleValue)
                return doubleValue;
            if (instruction.OpCode == OpCodes.Ldc_R4 && instruction.Operand is float floatValue)
                return floatValue;

            return null;
        }

        private static bool FieldsMatch(FieldInfo candidate, FieldInfo target)
        {
            return candidate.Module == target.Module && candidate.MetadataToken == target.MetadataToken;
        }

        private readonly record struct IlInstruction(int Offset, OpCode OpCode, object? Operand);

        private static bool NextMeaningfulOpCodeIsConditionalBranch(byte[] il, int offset)
        {
            const int maxInstructionsToInspect = 8;
            int inspectedInstructions = 0;

            while (offset < il.Length && inspectedInstructions < maxInstructionsToInspect)
            {
                OpCode opCode = ReadOpCode(il, ref offset);
                offset += OperandSize(opCode.OperandType, il, offset);
                if (opCode == OpCodes.Nop)
                    continue;

                inspectedInstructions++;
                if (opCode.FlowControl == FlowControl.Cond_Branch)
                    return true;
                if (opCode.OperandType == OperandType.InlineMethod)
                    return false;
            }

            return false;
        }

        private static IEnumerable<MethodBase> CalledMethods(MethodInfo method)
        {
            byte[] il = method.GetMethodBody()?.GetILAsByteArray()
                ?? throw new InvalidDataException($"{method.DeclaringType?.FullName}.{method.Name}: method body is unavailable.");
            Module module = method.Module;
            Type[] typeArguments = method.DeclaringType?.GetGenericArguments() ?? Type.EmptyTypes;
            Type[] methodArguments = method.GetGenericArguments();

            for (int offset = 0; offset < il.Length;)
            {
                OpCode opCode = ReadOpCode(il, ref offset);
                if (opCode.OperandType == OperandType.InlineMethod)
                {
                    int metadataToken = BitConverter.ToInt32(il, offset);
                    offset += 4;

                    MethodBase? calledMethod;
                    try
                    {
                        calledMethod = module.ResolveMethod(metadataToken, typeArguments, methodArguments);
                    }
                    catch (ArgumentException)
                    {
                        continue;
                    }

                    if (calledMethod is not null)
                        yield return calledMethod;
                }
                else
                {
                    offset += OperandSize(opCode.OperandType, il, offset);
                }
            }
        }

        private static OpCode ReadOpCode(byte[] il, ref int offset)
        {
            byte value = il[offset++];
            if (value != 0xFE)
                return SingleByteOpCodes[value];

            return MultiByteOpCodes[il[offset++]];
        }

        private static int OperandSize(OperandType operandType, byte[] il, int offset)
        {
            return operandType switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineBrTarget or OperandType.InlineField or OperandType.InlineI or OperandType.InlineMethod or OperandType.InlineSig or OperandType.InlineString or OperandType.InlineTok or OperandType.InlineType or OperandType.ShortInlineR => 4,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => 4 + (BitConverter.ToInt32(il, offset) * 4),
                _ => throw new InvalidDataException($"Unsupported IL operand type {operandType}.")
            };
        }

        private static bool GenericMethodsMatch(MethodBase candidate, MethodInfo genericMethodDefinition, Type genericArgument)
        {
            if (candidate is not MethodInfo candidateMethod || !candidateMethod.IsGenericMethod)
                return false;

            MethodInfo candidateDefinition = candidateMethod.IsGenericMethodDefinition
                ? candidateMethod
                : candidateMethod.GetGenericMethodDefinition();
            if (candidateDefinition.Module != genericMethodDefinition.Module || candidateDefinition.MetadataToken != genericMethodDefinition.MetadataToken)
                return false;

            Type[] genericArguments = candidateMethod.GetGenericArguments();
            return genericArguments.Length == 1 && genericArguments[0] == genericArgument;
        }

        private static string FormatGenericMethod(MethodInfo genericMethodDefinition, Type genericArgument)
        {
            return $"{genericMethodDefinition.DeclaringType?.FullName}.{genericMethodDefinition.Name}<{genericArgument.FullName}>";
        }

        private static bool MethodsMatch(MethodBase candidate, MethodInfo target)
        {
            return candidate.Module == target.Module && candidate.MetadataToken == target.MetadataToken;
        }

        private static string MethodKey(MethodBase method)
        {
            return $"{method.Module.ModuleVersionId:N}:{method.MetadataToken}";
        }

        private static readonly OpCode[] SingleByteOpCodes = BuildOpCodeTable(multiByte: false);
        private static readonly OpCode[] MultiByteOpCodes = BuildOpCodeTable(multiByte: true);

        private static OpCode[] BuildOpCodeTable(bool multiByte)
        {
            OpCode[] table = new OpCode[0x100];
            foreach (FieldInfo field in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (field.GetValue(null) is not OpCode opCode)
                    continue;

                ushort value = (ushort)opCode.Value;
                if (multiByte)
                {
                    if ((value & 0xFF00) == 0xFE00)
                        table[value & 0xFF] = opCode;
                }
                else if (value < 0x100)
                {
                    table[value] = opCode;
                }
            }

            return table;
        }

        private static void ValidateCurrentClientNoticeFixtures()
        {
            JObject loginNotice = JObject.Parse(File.ReadAllText(ResourcePath("Configs", "Notices", "4.5.0", "LoginNotice.json")));
            AssertEqual("6a194a09f1b4a1288a8994ca", loginNotice.Value<string>("Id"), "LoginNotice Id");
            AssertEqual(1780042249545, loginNotice.Value<long>("ModifyTime"), "LoginNotice ModifyTime");
            AssertEqual("client/notice/html/6a1949e1f1b4a1288a8994c9.html", loginNotice.Value<string>("HtmlUrl"), "LoginNotice HtmlUrl");

            JObject scrollTextNotice = JObject.Parse(File.ReadAllText(ResourcePath("Configs", "Notices", "4.5.0", "ScrollTextNotice.json")));
            AssertEqual("6a194a9df1b4a1288a8994cb", scrollTextNotice.Value<string>("Id"), "ScrollTextNotice Id");
            AssertEqual(300, scrollTextNotice.Value<int>("ScrollInterval"), "ScrollTextNotice ScrollInterval");
            if (!scrollTextNotice.Value<string>("Content")!.Contains("Homecoming Voyage", StringComparison.Ordinal))
                throw new InvalidDataException("ScrollTextNotice content is not the current 4.5.0 notice.");

            JObject scrollPicNotice = JObject.Parse(File.ReadAllText(ResourcePath("Configs", "Notices", "4.5.0", "ScrollPicNotice.json")));
            AssertEqual("6a1e16a2f1b4a13fd8bf490e", scrollPicNotice.Value<string>("Id"), "ScrollPicNotice Id");
            AssertEqual(10, scrollPicNotice.Value<JArray>("Content")!.Count, "ScrollPicNotice content count");
            foreach (JObject content in scrollPicNotice.Value<JArray>("Content")!.Cast<JObject>())
            {
                string picAddr = RequiredNonEmptyString(content, "PicAddr", "ScrollPicNotice content");
                string[] picPathParts = picAddr.Split('/');
                string picPath = ResourcePath(["Configs", "Notices", "4.5.0", .. picPathParts]);
                if (!File.Exists(picPath))
                    throw new FileNotFoundException($"ScrollPicNotice image fixture missing: {picAddr}", picPath);
            }

            JArray gameNotices = JArray.Parse(File.ReadAllText(ResourcePath("Configs", "Notices", "4.5.0", "GameNotice.json")));
            AssertEqual(16, gameNotices.Count, "GameNotice count");
            AssertEqual("EDEN BROADCAST", gameNotices[0]!.Value<string>("Title"), "GameNotice first title");
        }

        private static async Task ValidateCurrentClientNoticeEndpoints()
        {
            await using WebApplication app = CreateConfigControllerTestApp();
            await app.StartAsync();

            try
            {
                using HttpClient client = new()
                {
                    BaseAddress = new Uri(BoundAddress(app))
                };

                string[] endpoints =
                [
                    "/prod/client/notice/config/prod-encdn-tx/com.kurogame.pc.punishing.grayraven.en/4.5.0/SecondMenuNotice.json",
                    "/prod/client/notice/config/prod-encdn-tx/com.kurogame.pc.punishing.grayraven.en/4.5.0/PopUpPicNotice.json",
                    "/prod/client/notice/config/prod-encdn-tx/com.kurogame.pc.punishing.grayraven.en/4.5.0/ScrollPicNotice.json",
                ];

                foreach (string endpoint in endpoints)
                {
                    using HttpResponseMessage response = await client.GetAsync(endpoint);
                    string body = await response.Content.ReadAsStringAsync();

                    if (response.StatusCode != HttpStatusCode.OK)
                        throw new InvalidDataException($"{endpoint}: expected HTTP 200, got {(int)response.StatusCode} {response.StatusCode}. Body: {body}");

                    AssertCurrentClientNoticePayload(JObject.Parse(body), endpoint);
                }

                await AssertNoticeVersionTraversalDoesNotServeExternalFixture(client);

                using HttpResponseMessage picResponse = await client.GetAsync("/prod/client/notice/pic/6a1e1534f1b4a13fd8bf4904.png");
                byte[] picBody = await picResponse.Content.ReadAsByteArrayAsync();
                if (picResponse.StatusCode != HttpStatusCode.OK)
                    throw new InvalidDataException($"notice pic endpoint: expected HTTP 200, got {(int)picResponse.StatusCode} {picResponse.StatusCode}.");
                if (picBody.Length < 8 || picBody[0] != 0x89 || picBody[1] != 0x50 || picBody[2] != 0x4E || picBody[3] != 0x47)
                    throw new InvalidDataException("notice pic endpoint did not return PNG data.");

                await AssertVersion46ScrollPictureFixtures(client);
                foreach (string missingPicEndpoint in new[]
                {
                    "/prod/client/notice/pic/unknown-notice.png",
                    "/prod/client/notice/pic/%2E%2E%2FScrollPicNotice.json",
                })
                {
                    using HttpResponseMessage missingPicResponse = await client.GetAsync(missingPicEndpoint);
                    if (missingPicResponse.StatusCode != HttpStatusCode.NotFound)
                        throw new InvalidDataException($"{missingPicEndpoint}: expected HTTP 404, got {(int)missingPicResponse.StatusCode} {missingPicResponse.StatusCode}.");
                }

                (string endpoint, string title)[] noticeHtmlEndpoints = CurrentClientNoticeHtmlEndpoints().ToArray();
                AssertCurrentClientNoticeHtmlEndpointIsCovered(noticeHtmlEndpoints, "/prod/client/notice/html/6a1e0fcbf1b4a13fd8bf48ff.html");
                foreach ((string endpoint, string title) in noticeHtmlEndpoints)
                    await AssertCurrentClientNoticeHtmlEndpoint(client, endpoint, title);

                foreach (string missingEndpoint in new[]
                {
                    "/prod/client/notice/html/unknown-notice.html",
                    "/prod/client/notice/html/unknown-notice.txt",
                })
                {
                    using HttpResponseMessage missingResponse = await client.GetAsync(missingEndpoint);
                    if (missingResponse.StatusCode != HttpStatusCode.NotFound)
                    {
                        string missingBody = await missingResponse.Content.ReadAsStringAsync();
                        throw new InvalidDataException($"{missingEndpoint}: expected HTTP 404, got {(int)missingResponse.StatusCode} {missingResponse.StatusCode}. Body: {missingBody}");
                    }
                }
            }
            finally
            {
                await app.StopAsync();
            }
        }

        private static async Task AssertVersion46ScrollPictureFixtures(HttpClient client)
        {
            const string requestedPicture = "6a5956d3f1b4a1481fc346ce.png";
            JObject scrollPicNotice = JObject.Parse(File.ReadAllText(
                ResourcePath("Configs", "Notices", "4.6.0", "ScrollPicNotice.json")));
            JArray pictures = scrollPicNotice.Value<JArray>("Content")
                ?? throw new InvalidDataException("4.6 ScrollPicNotice omitted Content.");

            foreach (JObject picture in pictures.OfType<JObject>())
            {
                string picAddr = RequiredNonEmptyString(picture, "PicAddr", "4.6 ScrollPicNotice Content");
                const string pictureDirectory = "client/notice/pic/";
                if (!picAddr.StartsWith(pictureDirectory, StringComparison.Ordinal)
                    || picAddr[pictureDirectory.Length..].Contains('/')
                    || picAddr[pictureDirectory.Length..].Length == 0)
                {
                    throw new InvalidDataException($"4.6 ScrollPicNotice contains unsafe picture path '{picAddr}'.");
                }

                string localPicture = ResourcePath(
                    ["Configs", "Notices", "4.6.0", .. picAddr.Split('/', StringSplitOptions.RemoveEmptyEntries)]);
                if (!File.Exists(localPicture))
                    throw new FileNotFoundException($"4.6 ScrollPicNotice picture is not installed: {picAddr}", localPicture);
            }

            using HttpResponseMessage response = await client.GetAsync($"/prod/client/notice/pic/{requestedPicture}");
            byte[] body = await response.Content.ReadAsByteArrayAsync();
            if (response.StatusCode != HttpStatusCode.OK)
                throw new InvalidDataException($"/prod/client/notice/pic/{requestedPicture}: expected HTTP 200, got {(int)response.StatusCode} {response.StatusCode}.");
            string expectedMediaType = NoticeImageMediaType(body, $"/prod/client/notice/pic/{requestedPicture}");
            if (!string.Equals(response.Content.Headers.ContentType?.MediaType, expectedMediaType, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"/prod/client/notice/pic/{requestedPicture}: expected {expectedMediaType} Content-Type for its image bytes, got '{response.Content.Headers.ContentType}'.");
        }

        private static async Task AssertNoticeVersionTraversalDoesNotServeExternalFixture(HttpClient client)
        {
            const string sentinelId = "ascnet-notice-version-traversal-sentinel";
            string currentFixturePath = ResourcePath("Configs", "Notices", "4.5.0", "SecondMenuNotice.json");
            string noticesRoot = Directory.GetParent(Path.GetDirectoryName(currentFixturePath)!)!.FullName;
            string configsRoot = Directory.GetParent(noticesRoot)!.FullName;
            string externalFixturePath = Path.Combine(configsRoot, "SecondMenuNotice.json");
            string? previousExternalFixture = File.Exists(externalFixturePath)
                ? File.ReadAllText(externalFixturePath)
                : null;

            JObject externalFixture = new()
            {
                ["Id"] = sentinelId,
                ["ModifyTime"] = 1,
                ["Content"] = new JArray(new JObject
                {
                    ["Id"] = "sentinel",
                    ["Title"] = "Traversal Sentinel",
                    ["SubTitle"] = "This file is outside Configs/Notices/<version>.",
                    ["JumpType"] = "1",
                    ["JumpAddr"] = "https://invalid.ascnet.local/traversal-sentinel",
                    ["BeginTime"] = 0,
                    ["EndTime"] = 1,
                    ["StyleType"] = "2",
                    ["AppearanceDay"] = new JArray(),
                    ["AppearanceTime"] = new JArray(),
                    ["TipResetTime"] = 0,
                    ["ModifyTime"] = "1"
                }),
                ["LoginPlatformList"] = new JArray(0, 1, 2)
            };

            try
            {
                File.WriteAllText(externalFixturePath, externalFixture.ToString(Formatting.None));

                Microsoft.AspNetCore.Http.DefaultHttpContext directContext = new();
                directContext.Request.RouteValues["version"] = "..";
                Type configController = Type.GetType("AscNet.SDKServer.Controllers.ConfigController, AscNet.SDKServer", throwOnError: true)!;
                MethodInfo handleSecondMenuNoticeRequest = configController.GetMethod("HandleSecondMenuNoticeRequest", BindingFlags.NonPublic | BindingFlags.Static)!;
                string directBody = (string)handleSecondMenuNoticeRequest.Invoke(null, [directContext])!;
                AssertNoticeTraversalBodyDoesNotServeExternalFixture(directBody, "SecondMenuNotice direct route value '..'", sentinelId, externalFixturePath);

                string endpoint = "/prod/client/notice/config/prod-encdn-tx/com.kurogame.pc.punishing.grayraven.en/.%2E/SecondMenuNotice.json";
                using HttpResponseMessage response = await client.GetAsync(endpoint);
                string body = await response.Content.ReadAsStringAsync();

                if (response.StatusCode == HttpStatusCode.OK)
                {
                    AssertNoticeTraversalBodyDoesNotServeExternalFixture(body, endpoint, sentinelId, externalFixturePath);
                }
            }
            finally
            {
                if (previousExternalFixture is null)
                {
                    if (File.Exists(externalFixturePath))
                        File.Delete(externalFixturePath);
                }
                else
                {
                    File.WriteAllText(externalFixturePath, previousExternalFixture);
                }
            }
        }

        private static string NoticeImageMediaType(byte[] body, string endpoint)
        {
            if (body.Length >= 8 && body.AsSpan(0, 8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
                return "image/png";
            if (body.Length >= 12
                && body.AsSpan(0, 4).SequenceEqual("RIFF"u8)
                && body.AsSpan(8, 4).SequenceEqual("WEBP"u8))
            {
                return "image/webp";
            }

            throw new InvalidDataException($"{endpoint}: expected non-empty PNG or WebP image bytes.");
        }

        private static void AssertNoticeTraversalBodyDoesNotServeExternalFixture(string body, string name, string sentinelId, string externalFixturePath)
        {
            if (JToken.Parse(body) is JObject payload
                && string.Equals(payload.Value<string>("Id"), sentinelId, StringComparison.Ordinal))
            {
                throw new InvalidDataException($"{name}: unsafe notice version traversal served fixture outside Configs/Notices/<version>: {externalFixturePath}");
            }
        }

        private static void AssertCurrentClientNoticePayload(JObject payload, string endpoint)
        {
            _ = RequiredNonEmptyString(payload, "Id", endpoint);
            _ = RequiredValue<long>(payload, "ModifyTime", JTokenType.Integer, endpoint);
            _ = RequiredToken(payload, "Content", JTokenType.Array, endpoint);
            _ = RequiredToken(payload, "LoginPlatformList", JTokenType.Array, endpoint);
        }

        private static IEnumerable<(string Endpoint, string Title)> CurrentClientNoticeHtmlEndpoints()
        {
            JObject loginNotice = JObject.Parse(File.ReadAllText(ResourcePath("Configs", "Notices", "4.5.0", "LoginNotice.json")));
            yield return NoticeHtmlEndpoint(
                RequiredNonEmptyString(loginNotice, "HtmlUrl", "LoginNotice"),
                RequiredNonEmptyString(loginNotice, "Title", "LoginNotice"));

            JArray gameNotices = JArray.Parse(File.ReadAllText(ResourcePath("Configs", "Notices", "4.5.0", "GameNotice.json")));
            foreach (JObject notice in gameNotices.OfType<JObject>())
            {
                foreach (JObject content in (notice.Value<JArray>("Content") ?? new JArray()).OfType<JObject>())
                {
                    yield return NoticeHtmlEndpoint(
                        RequiredNonEmptyString(content, "Url", "GameNotice Content"),
                        RequiredNonEmptyString(content, "Title", "GameNotice Content"));
                }
            }
        }

        private static (string Endpoint, string Title) NoticeHtmlEndpoint(string htmlUrl, string title)
        {
            string[] parts = htmlUrl.Split('/', StringSplitOptions.RemoveEmptyEntries);
            string fileName = parts.Length == 0 ? string.Empty : parts[^1];
            if (!fileName.EndsWith(".html", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"{htmlUrl}: expected notice HTML URL ending in .html.");

            return ($"/prod/client/notice/html/{fileName}", title);
        }

        private static void AssertCurrentClientNoticeHtmlEndpointIsCovered((string Endpoint, string Title)[] endpoints, string expectedEndpoint)
        {
            if (!endpoints.Any(endpoint => endpoint.Endpoint == expectedEndpoint))
                throw new InvalidDataException($"Current GameNotice fixture does not reference required notice HTML endpoint {expectedEndpoint}.");
        }

        private static async Task AssertCurrentClientNoticeHtmlEndpoint(HttpClient client, string endpoint, string _)
        {
            using HttpResponseMessage response = await client.GetAsync(endpoint);
            string body = await response.Content.ReadAsStringAsync();

            if (response.StatusCode != HttpStatusCode.OK)
                throw new InvalidDataException($"{endpoint}: expected HTTP 200, got {(int)response.StatusCode} {response.StatusCode}. Body: {body}");

            string? mediaType = response.Content.Headers.ContentType?.MediaType;
            if (!string.Equals(mediaType, "text/html", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"{endpoint}: expected text/html Content-Type, got '{response.Content.Headers.ContentType}'.");

            if (body.Length == 0)
                throw new InvalidDataException($"{endpoint}: expected non-empty HTML body.");

        }

        private static void ValidateSteamClientConfig()
        {
            Type configController = Type.GetType("AscNet.SDKServer.Controllers.ConfigController, AscNet.SDKServer", throwOnError: true)!;

            MethodInfo getPackageConfig = configController.GetMethod("GetPackageConfig", BindingFlags.NonPublic | BindingFlags.Static)!;
            object packageConfig = getPackageConfig.Invoke(null, ["com.kurogame.pc.punishing.grayraven.en", true])!;
            AssertEqual("http://prod-encdn-ak.pgr-game.com/prod", packageConfig.GetType().GetField("Item1")!.GetValue(packageConfig), "Steam PrimaryCdns");
            AssertEqual("http://prod-encdn-aliyun.kurogame.net/prod", packageConfig.GetType().GetField("Item2")!.GetValue(packageConfig), "Steam SecondaryCdns");
            AssertEqual(205, packageConfig.GetType().GetField("Item3")!.GetValue(packageConfig), "Steam Channel");

            MethodInfo addCurrentClientConfig = configController.GetMethod("AddCurrentClientConfig", BindingFlags.NonPublic | BindingFlags.Static)!;
            List<RemoteConfig> remoteConfigs = new();
            ServerVersionConfig versionConfig = new()
            {
                DocumentVersion = "4.5.12",
                LaunchModuleVersion = "4.5.12",
                IndexMd5 = "c5d4baac85a6e37b8109ea43dc045d31",
                IndexSha1 = "23aa5943c6b89d62ed6c1acea573e6ac2970b4bf",
                LaunchIndexSha1 = "b4ae904215964fe6dfc2d3c5f04bfd1ccf53b659"
            };
            addCurrentClientConfig.Invoke(null, [remoteConfigs, "com.kurogame.pc.punishing.grayraven.en", "4.5.0", versionConfig, "http://127.0.0.1:8080"]);

            AssertEqual("205", ConfigValue(remoteConfigs, "Channel"), "Steam Channel config");
            AssertEqual("4.5.12", ConfigValue(remoteConfigs, "DocumentVersion"), "Steam DocumentVersion config");
            AssertEqual("4.5.12", ConfigValue(remoteConfigs, "LaunchModuleVersion"), "Steam LaunchModuleVersion config");
            AssertEqual("http://127.0.0.1:8080/api/XPay/KuroPayResult", ConfigValue(remoteConfigs, "KuroPayCallbackUrl"), "KuroPayCallbackUrl");
            AssertEqual("http://127.0.0.1:8080/api/XPay/KuroPayResult", ConfigValue(remoteConfigs, "PcPayCallbackUrl"), "PcPayCallbackUrl");
            AssertEqual("0", ConfigValue(remoteConfigs, "IsHideFunc"), "IsHideFunc config");
            AssertEqual("0", ConfigValue(remoteConfigs, "IsHideFuncAndroid"), "IsHideFuncAndroid config");
        }

        private const string KuroSdkDummyEmail = "krsdk-test@ascnet.local";
        private const string KuroSdkDummyToken = "krsdk-local-token";
        private const string KuroSdkDummySteamId = "76561198000000000";
        private const string KuroSdkDummyCuid = "steam-76561198000000000";
        private const string KuroSdkDummyUsername = "SteamUser76561198000000000";
        private const int KuroSdkDummyLoginType = 37;
        private const string KuroSdkDummyMark = "ascnet-steam-login-mark";

        private static async Task ValidateKuroSdkCompatibilityEndpoints()
        {
            string? previousPublicHttpOrigin = Environment.GetEnvironmentVariable("ASCNET_PUBLIC_HTTP_ORIGIN");
            Environment.SetEnvironmentVariable("ASCNET_PUBLIC_HTTP_ORIGIN", null);
            await using WebApplication app = CreateKuroSdkTestApp();
            await app.StartAsync();

            try
            {
                using HttpClient client = new()
                {
                    BaseAddress = new Uri(BoundAddress(app))
                };

                KuroSdkEndpointContract[] endpoints =
                [
                    new("/sdkcom/v2/login/emailPwd.lg", AssertKuroSdkLoginData),
                    new("/sdkcom/v2/login/third/steam.lg", AssertKuroSdkLoginData),
                    new("/sdkcom/v2/login/auto.lg", AssertKuroSdkLoginData),
                    new("/sdkcom/v2/login/real-name/login.lg", AssertKuroSdkLoginData),
                    new("/sdkcom/v2/login/preambleCode.lg", AssertKuroSdkLoginData),
                    new("/sdkcom/v2/auth/getToken.lg", AssertKuroSdkAccessTokenData),
                    new("/sdkcom/v2/user/oauth/code/generate.lg", AssertKuroSdkOauthCodeData),
                    new("/sdkcom/v2/user/game/role.lg", AssertKuroSdkEmptyData),
                    new("/sdkcom/v2/heartbeat/tokenCheck.lg", AssertKuroSdkEmptyData),
                    new("/sdkcom/v2/bind/device/status.lg", AssertKuroSdkEmptyData),
                    new("/sdkcom/v2/real-name-info/check.lg", AssertKuroSdkRealNameCheckData),
                ];

                foreach (KuroSdkEndpointContract endpoint in endpoints)
                {
                    using HttpRequestMessage request = new(HttpMethod.Post, $"{endpoint.Path}?{KuroSdkHandoffQuery()}")
                    {
                        Content = new StringContent("{}", Encoding.UTF8, "application/json")
                    };
                    using HttpResponseMessage response = await client.SendAsync(request);
                    string body = await response.Content.ReadAsStringAsync();

                    if (response.StatusCode != HttpStatusCode.OK)
                        throw new InvalidDataException($"{endpoint.Path}: expected HTTP 200, got {(int)response.StatusCode} {response.StatusCode}. Body: {body}");

                    JObject payload = JObject.Parse(body);
                    AssertKuroSdkSuccessEnvelope(payload, endpoint.Path);
                    endpoint.AssertData(RequiredObject(payload, "data", endpoint.Path), endpoint.Path);
                }

                using HttpRequestMessage formLoginRequest = new(HttpMethod.Post, "/sdkcom/v2/login/third/steam.lg")
                {
                    Content = new FormUrlEncodedContent(KuroSdkHandoffFields())
                };
                using HttpResponseMessage formLoginResponse = await client.SendAsync(formLoginRequest);
                string formLoginBody = await formLoginResponse.Content.ReadAsStringAsync();

                if (formLoginResponse.StatusCode != HttpStatusCode.OK)
                    throw new InvalidDataException($"/sdkcom/v2/login/third/steam.lg form: expected HTTP 200, got {(int)formLoginResponse.StatusCode} {formLoginResponse.StatusCode}. Body: {formLoginBody}");

                JObject formLoginPayload = JObject.Parse(formLoginBody);
                AssertKuroSdkSuccessEnvelope(formLoginPayload, "/sdkcom/v2/login/third/steam.lg form");
                AssertKuroSdkLoginData(RequiredObject(formLoginPayload, "data", "/sdkcom/v2/login/third/steam.lg form"), "/sdkcom/v2/login/third/steam.lg form");

                using HttpRequestMessage markRequest = new(HttpMethod.Post, $"/sdkcom/v2/login/third/pc/mark.lg?{KuroSdkHandoffQuery(mark: KuroSdkDummyMark)}")
                {
                    Content = new StringContent("{}", Encoding.UTF8, "application/json")
                };
                using HttpResponseMessage markResponse = await client.SendAsync(markRequest);
                string markBody = await markResponse.Content.ReadAsStringAsync();

                if (markResponse.StatusCode != HttpStatusCode.OK)
                    throw new InvalidDataException($"/sdkcom/v2/login/third/pc/mark.lg: expected HTTP 200, got {(int)markResponse.StatusCode} {markResponse.StatusCode}. Body: {markBody}");

                JObject markPayload = JObject.Parse(markBody);
                AssertKuroSdkSuccessEnvelope(markPayload, "/sdkcom/v2/login/third/pc/mark.lg");
                AssertKuroSdkThirdLoginMarkData(RequiredObject(markPayload, "data", "/sdkcom/v2/login/third/pc/mark.lg"), "/sdkcom/v2/login/third/pc/mark.lg");

                using HttpRequestMessage browserRequest = new(HttpMethod.Post, $"/sdkcom/v2/login/third/pc/browser.lg?{KuroSdkHandoffQuery(mark: KuroSdkDummyMark)}")
                {
                    Content = new StringContent("{}", Encoding.UTF8, "application/json")
                };
                using HttpResponseMessage browserResponse = await client.SendAsync(browserRequest);
                string browserBody = await browserResponse.Content.ReadAsStringAsync();

                if (browserResponse.StatusCode != HttpStatusCode.OK)
                    throw new InvalidDataException($"/sdkcom/v2/login/third/pc/browser.lg: expected HTTP 200, got {(int)browserResponse.StatusCode} {browserResponse.StatusCode}. Body: {browserBody}");

                JObject browserPayload = JObject.Parse(browserBody);
                AssertKuroSdkSuccessCodeAndMessage(browserPayload, "/sdkcom/v2/login/third/pc/browser.lg");
                string browserUrl = RequiredValue<string>(browserPayload, "url", JTokenType.String, "/sdkcom/v2/login/third/pc/browser.lg");
                AssertEqual(browserUrl, RequiredValue<string>(browserPayload, "data", JTokenType.String, "/sdkcom/v2/login/third/pc/browser.lg"), "/sdkcom/v2/login/third/pc/browser.lg data");
                AssertKuroSdkLocalLoginUrl(browserUrl, "/sdkcom/v2/login/third/pc/browser.lg url", KuroSdkDummyMark, KuroSdkDummyLoginType.ToString());

                string[] systemConfigEndpoints =
                [
                    "/sdkcom/v2/sys/europe/config.lg",
                    "/sdkcom/v2/sys/conf.lg",
                ];

                foreach (string systemConfigEndpoint in systemConfigEndpoints)
                {
                    using HttpResponseMessage systemConfigResponse = await client.GetAsync(systemConfigEndpoint);
                    string systemConfigBody = await systemConfigResponse.Content.ReadAsStringAsync();

                    if (systemConfigResponse.StatusCode != HttpStatusCode.OK)
                        throw new InvalidDataException($"{systemConfigEndpoint}: expected HTTP 200, got {(int)systemConfigResponse.StatusCode} {systemConfigResponse.StatusCode}. Body: {systemConfigBody}");

                    JObject payload = JObject.Parse(systemConfigBody);
                    AssertKuroSdkSuccessEnvelope(payload, systemConfigEndpoint);
                    AssertKuroSdkSystemConfigData(RequiredObject(payload, "data", systemConfigEndpoint), systemConfigEndpoint);
                }

                using HttpResponseMessage playerConfigResponse = await client.GetAsync("/sdkcom/v2/sys/player-config.json");
                string playerConfigBody = await playerConfigResponse.Content.ReadAsStringAsync();

                if (playerConfigResponse.StatusCode != HttpStatusCode.OK)
                    throw new InvalidDataException($"/sdkcom/v2/sys/player-config.json: expected HTTP 200, got {(int)playerConfigResponse.StatusCode} {playerConfigResponse.StatusCode}. Body: {playerConfigBody}");

                AssertKuroSdkSystemConfigData(JObject.Parse(playerConfigBody), "/sdkcom/v2/sys/player-config.json");
            }
            finally
            {
                await app.StopAsync();
                Environment.SetEnvironmentVariable("ASCNET_PUBLIC_HTTP_ORIGIN", previousPublicHttpOrigin);
            }
        }

        private static WebApplication CreateKuroSdkTestApp()
        {
            WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                Args = ["--urls", "http://127.0.0.1:0"]
            });
            builder.Logging.ClearProviders();
            builder.WebHost.UseUrls("http://127.0.0.1:0");

            WebApplication app = builder.Build();
            Type kuroSdkController = Type.GetType("AscNet.SDKServer.Controllers.KuroSdkController, AscNet.SDKServer", throwOnError: true)!;
            kuroSdkController.GetMethod("Register", BindingFlags.Public | BindingFlags.Static)!.Invoke(null, [app]);
            return app;
        }

        private static WebApplication CreateConfigControllerTestApp()
        {
            WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                Args = ["--urls", "http://127.0.0.1:0"]
            });
            builder.Logging.ClearProviders();
            builder.WebHost.UseUrls("http://127.0.0.1:0");

            WebApplication app = builder.Build();
            Type configController = Type.GetType("AscNet.SDKServer.Controllers.ConfigController, AscNet.SDKServer", throwOnError: true)!;
            configController.GetMethod("Register", BindingFlags.Public | BindingFlags.Static)!.Invoke(null, [app]);
            return app;
        }

        private static string BoundAddress(WebApplication app)
        {
            IServerAddressesFeature? addressesFeature = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>();
            string? address = addressesFeature?.Addresses.FirstOrDefault(address => address.StartsWith("http://127.0.0.1:", StringComparison.Ordinal));

            if (address is null)
                throw new InvalidDataException("Test server did not publish a loopback HTTP address.");

            return address;
        }

        private static void AssertKuroSdkSuccessEnvelope(JObject payload, string endpoint)
        {
            AssertKuroSdkSuccessCodeAndMessage(payload, endpoint);
            _ = RequiredObject(payload, "data", endpoint);
        }

        private static void AssertKuroSdkLoginData(JObject data, string endpoint)
        {
            _ = RequiredValue<int>(data, "id", JTokenType.Integer, endpoint);
            AssertEqual(KuroSdkDummyCuid, RequiredNonEmptyString(data, "cuid", endpoint), $"{endpoint} cuid");
            AssertEqual(KuroSdkDummyUsername, RequiredNonEmptyString(data, "username", endpoint), $"{endpoint} username");
            AssertEqual(KuroSdkDummyLoginType, RequiredValue<int>(data, "loginType", JTokenType.Integer, endpoint), $"{endpoint} loginType");
            _ = RequiredNonEmptyString(data, "code", endpoint);
            AssertEqual(KuroSdkDummyEmail, RequiredNonEmptyString(data, "email", endpoint), $"{endpoint} email");
            AssertEqual(KuroSdkDummyToken, RequiredNonEmptyString(data, "autoToken", endpoint), $"{endpoint} autoToken");
            AssertEqual(KuroSdkDummyToken, RequiredNonEmptyString(data, "token", endpoint), $"{endpoint} token");
            _ = RequiredValue<int>(data, "bindDevStat", JTokenType.Integer, endpoint);
            _ = RequiredValue<int>(data, "idStat", JTokenType.Integer, endpoint);
            _ = RequiredValue<int>(data, "firstLgn", JTokenType.Integer, endpoint);
            _ = RequiredValue<string>(data, "bindDevMsg", JTokenType.String, endpoint);
            _ = RequiredValue<int>(data, "realNameMethod", JTokenType.Integer, endpoint);
            _ = RequiredValue<string>(data, "thirdNickName", JTokenType.String, endpoint);
            _ = RequiredValue<int>(data, "bindDevSwitch", JTokenType.Integer, endpoint);
            _ = RequiredValue<string>(data, "realNameUrl", JTokenType.String, endpoint);
            _ = RequiredValue<string>(data, "realNameKey", JTokenType.String, endpoint);
        }

        private static void AssertKuroSdkAccessTokenData(JObject data, string endpoint)
        {
            _ = RequiredNonEmptyString(data, "access_token", endpoint);
            _ = RequiredValue<int>(data, "expires_in", JTokenType.Integer, endpoint);
        }

        private static void AssertKuroSdkOauthCodeData(JObject data, string endpoint)
        {
            _ = RequiredNonEmptyString(data, "oauthCode", endpoint);
            _ = RequiredNonEmptyString(data, "code", endpoint);
        }
        private static void AssertKuroSdkThirdLoginMarkData(JObject data, string endpoint)
        {
            AssertEqual(1, RequiredValue<int>(data, "ready", JTokenType.Integer, endpoint), $"{endpoint} ready");
            AssertEqual(KuroSdkDummyMark, RequiredNonEmptyString(data, "mark", endpoint), $"{endpoint} mark");
        }



        private static void AssertKuroSdkSystemConfigData(JObject data, string endpoint)
        {
            JArray links = (JArray)RequiredToken(data, "link", JTokenType.Array, endpoint);
            if (links.Count == 0)
                throw new InvalidDataException($"{endpoint} link: expected at least one CDN entry.");
            if (links[0] is not JObject firstLink)
                throw new InvalidDataException($"{endpoint} link[0]: expected JSON Object, got {links[0].Type}.");
            _ = RequiredNonEmptyString(firstLink, "url", $"{endpoint} link[0]");
            _ = RequiredValue<int>(firstLink, "weight", JTokenType.Integer, $"{endpoint} link[0]");
            _ = RequiredValue<int>(data, "clientSwitch", JTokenType.Integer, endpoint);
            _ = RequiredNonEmptyString(data, "pcGeetestUrl", endpoint);
            _ = RequiredNonEmptyString(data, "accCenterUrl", endpoint);
            JObject clientUrlConfig = JObject.Parse(RequiredNonEmptyString(data, "clientUrl", endpoint));
            _ = RequiredNonEmptyString(clientUrlConfig, "pcGeetestUrl", $"{endpoint} clientUrl");
            _ = RequiredNonEmptyString(clientUrlConfig, "accCenterUrl", $"{endpoint} clientUrl");
            AssertKuroSdkLocalLoginUrl(RequiredNonEmptyString(clientUrlConfig, "pcThirdLoginUrl", $"{endpoint} clientUrl"), $"{endpoint} clientUrl pcThirdLoginUrl");
            _ = RequiredNonEmptyString(clientUrlConfig, "kefu", $"{endpoint} clientUrl");
            _ = RequiredNonEmptyString(clientUrlConfig, "kefuServ", $"{endpoint} clientUrl");
            _ = RequiredValue<int>(clientUrlConfig, "sobot", JTokenType.Integer, $"{endpoint} clientUrl");
            _ = RequiredNonEmptyString(clientUrlConfig, "sobotRedDotUrl", $"{endpoint} clientUrl");
            _ = RequiredNonEmptyString(clientUrlConfig, "googlePcAuthResultUrl", $"{endpoint} clientUrl");
            _ = RequiredNonEmptyString(clientUrlConfig, "emailSystemUrl", $"{endpoint} clientUrl");
            _ = RequiredNonEmptyString(clientUrlConfig, "bizsiren", $"{endpoint} clientUrl");
            AssertKuroSdkLocalLoginUrl(RequiredNonEmptyString(data, "pcThirdLoginUrl", endpoint), $"{endpoint} pcThirdLoginUrl");
            _ = RequiredValue<int>(data, "thirdLogin", JTokenType.Integer, endpoint);
            _ = RequiredNonEmptyString(data, "kefu", endpoint);
            _ = RequiredNonEmptyString(data, "kefuServ", endpoint);
            _ = RequiredValue<int>(data, "sobot", JTokenType.Integer, endpoint);
            _ = RequiredNonEmptyString(data, "sobotRedDotUrl", endpoint);
            _ = RequiredNonEmptyString(data, "googlePcAuthResultUrl", endpoint);
            _ = RequiredNonEmptyString(data, "emailSystemUrl", endpoint);
            _ = RequiredValue<int>(data, "webviewIgnoreCertErrorForWin", JTokenType.Integer, endpoint);
            _ = RequiredValue<int>(data, "disableAgreementRemainDlgForWin", JTokenType.Integer, endpoint);
            _ = RequiredValue<int>(data, "PayEventFixedForPCSteam", JTokenType.Integer, endpoint);
        }

        private static void AssertKuroSdkSuccessCodeAndMessage(JObject payload, string endpoint)
        {
            AssertEqual(0, RequiredValue<int>(payload, "code", JTokenType.Integer, endpoint), $"{endpoint} code");
            AssertEqual("success", RequiredValue<string>(payload, "msg", JTokenType.String, endpoint), $"{endpoint} msg");
        }

        private static void AssertKuroSdkLocalLoginUrl(string value, string name, string? expectedMark = null, string? expectedType = null)
        {
            if (!Uri.TryCreate(value, UriKind.Absolute, out Uri? uri))
                throw new InvalidDataException($"{name}: expected an absolute local SDK URL, got '{value}'.");

            if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
                throw new InvalidDataException($"{name}: expected HTTP(S) local SDK URL, got '{value}'.");

            if (!uri.IsLoopback)
                throw new InvalidDataException($"{name}: expected loopback local SDK URL, got '{value}'.");

            AssertEqual("/sdkcom/v2/local/login", uri.AbsolutePath, name);

            if (expectedMark is not null || expectedType is not null)
            {
                Dictionary<string, string> query = ParseQueryString(uri.Query);
                if (expectedMark is not null)
                    AssertEqual(expectedMark, query.GetValueOrDefault("mark"), $"{name} mark");
                if (expectedType is not null)
                    AssertEqual(expectedType, query.GetValueOrDefault("type"), $"{name} type");
            }
        }


        private static void AssertKuroSdkEmptyData(JObject data, string endpoint)
        {
        }

        private static void AssertKuroSdkRealNameCheckData(JObject data, string endpoint)
        {
            _ = RequiredValue<int>(data, "realNameMethod", JTokenType.Integer, endpoint);
            _ = RequiredValue<string>(data, "realNameKey", JTokenType.String, endpoint);
            _ = RequiredValue<string>(data, "realNameUrl", JTokenType.String, endpoint);
        }

        private static JObject RequiredObject(JObject payload, string propertyName, string endpoint)
        {
            return (JObject)RequiredToken(payload, propertyName, JTokenType.Object, endpoint);
        }

        private static string RequiredNonEmptyString(JObject payload, string propertyName, string endpoint)
        {
            string value = RequiredValue<string>(payload, propertyName, JTokenType.String, endpoint);
            if (value.Length == 0)
                throw new InvalidDataException($"{endpoint} {propertyName}: expected non-empty string.");

            return value;
        }

        private static T RequiredValue<T>(JObject payload, string propertyName, JTokenType expectedType, string endpoint)
        {
            return RequiredToken(payload, propertyName, expectedType, endpoint).Value<T>()!;
        }

        private static JToken RequiredToken(JObject payload, string propertyName, JTokenType expectedType, string endpoint)
        {
            if (!payload.TryGetValue(propertyName, out JToken? token))
                throw new InvalidDataException($"{endpoint}: missing JSON field '{propertyName}'.");

            if (token.Type != expectedType)
                throw new InvalidDataException($"{endpoint} {propertyName}: expected JSON {expectedType}, got {token.Type}.");

            return token;
        }

        private static Dictionary<string, string> ParseQueryString(string query)
        {
            Dictionary<string, string> result = new();
            foreach (string part in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                int separator = part.IndexOf('=');
                string key = separator >= 0 ? part[..separator] : part;
                string value = separator >= 0 ? part[(separator + 1)..] : string.Empty;
                result[Uri.UnescapeDataString(key)] = Uri.UnescapeDataString(value);
            }

            return result;
        }

        private static Dictionary<string, string> KuroSdkHandoffFields(string? url = null, string? mark = null)
        {
            Dictionary<string, string> fields = new()
            {
                ["email"] = KuroSdkDummyEmail,
                ["token"] = KuroSdkDummyToken,
                ["steamId"] = KuroSdkDummySteamId,
                ["cuid"] = KuroSdkDummyCuid,
                ["username"] = KuroSdkDummyUsername,
                ["loginType"] = KuroSdkDummyLoginType.ToString()
            };

            if (url is not null)
                fields["url"] = url;
            if (mark is not null)
                fields["mark"] = mark;

            return fields;
        }

        private static string KuroSdkHandoffQuery(string? url = null, string? mark = null)
        {
            return string.Join("&", KuroSdkHandoffFields(url, mark).Select(field => $"{Uri.EscapeDataString(field.Key)}={Uri.EscapeDataString(field.Value)}"));
        }

        private sealed record KuroSdkEndpointContract(string Path, Action<JObject, string> AssertData);

        private static string ConfigValue(List<RemoteConfig> remoteConfigs, string key)
        {
            return remoteConfigs.Single(config => config.Key == key).Value;
        }

        private static void ValidateTableReaderConcurrency()
        {
            const int callerCount = 16;
            using Barrier start = new(callerCount);
            Task<List<CurrentTaskTable>>[] callers = Enumerable.Range(0, callerCount)
                .Select(_ => Task.Run(() =>
                {
                    start.SignalAndWait();
                    return TableReaderV2.Parse<CurrentTaskTable>();
                }))
                .ToArray();

            Task.WaitAll(callers);
            List<CurrentTaskTable> first = callers[0].Result;
            if (callers.Any(caller => !ReferenceEquals(first, caller.Result)))
                throw new InvalidDataException("TableReaderV2 concurrent cold load did not return one cached list.");
        }

        private static void UseResourceWorkingDirectory()
        {
            if (!File.Exists("Configs/version_config.json") && Directory.Exists("Resources/Configs"))
                Directory.SetCurrentDirectory("Resources");
        }

        private static string ResourcePath(params string[] segments)
        {
            string[][] candidates =
            [
                segments,
                ["Resources", ..segments],
                ["..", "Resources", ..segments],
            ];

            foreach (string[] candidate in candidates)
            {
                string path = Path.Combine(candidate);
                if (File.Exists(path))
                    return path;
            }

            throw new FileNotFoundException($"Resource file not found: {Path.Combine(segments)}");
        }

        private static void AssertWorldChatSeed(AscNet.GameServer.Handlers.NotifyWorldChat notifyWorldChat, string name)
        {
            if (notifyWorldChat.ChatMessages is null || notifyWorldChat.ChatMessages.Count == 0)
                throw new InvalidDataException($"{name}: expected at least one cached chat message.");

            AscNet.GameServer.Handlers.ChatData seedMessage = notifyWorldChat.ChatMessages[0];
            AssertEqual(AscNet.GameServer.Handlers.ChatChannelType.World, seedMessage.ChannelType, $"{name} first ChatMessages ChannelType");
            AssertEqual(true, seedMessage.SenderId != 0, $"{name} first ChatMessages nonzero SenderId");
        }

        private static void AssertEqual<T>(T expected, T actual, string name)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new InvalidDataException($"{name}: expected '{expected}', got '{actual}'.");
        }

        private static void AssertEmptyList<T>(ICollection<T>? values, string name)
        {
            if (values is null)
                throw new InvalidDataException($"{name}: expected an empty list, got nil.");
            if (values.Count != 0)
                throw new InvalidDataException($"{name}: expected an empty list, got {values.Count} entries.");
        }


    }
}
