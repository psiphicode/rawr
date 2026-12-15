// ==EMEVD==
// @docs    er-common.emedf.json
// @compress    DCX_KRAK
// @game    Sekiro
// @string    "N:\\GR\\data\\Param\\event\\common_func.emevd\u0000N:\\GR\\data\\Param\\event\\common_macro.emevd\u0000\u0000\u0000\u0000\u0000\u0000"
// @linked    [0,82]
// @version    3.5
// ==/EMEVD==

// コンストラクタ -- constructor
$Event(0, Default, function() {
    RegisterBonfire(1034500000, 1034501950, 0, 0, 0, 5);
    $InitializeCommonEvent(0, 9005810, 1034500703, 1034500001, 1034500951, 1034501951, 5);
    $InitializeCommonEvent(0, 90005100, 76247, 76247, 1034501981, 77230, 0, 78230, 78231, 78232, 78233, 78234, 78235, 78236, 78237, 78238, 78239);
    $InitializeCommonEvent(0, 900055278, 1034500739, 1034501739, 1506, 9320, 30050, 0, 0, 0);
    $InitializeCommonEvent(0, 900055278, 1034500739, 1034501701, 1506, 9320, 30050, 0, 0, 0);
    $InitializeCommonEvent(0, 900055278, 1034500739, 1034501702, 1506, 9320, 30050, 0, 0, 0);
    $InitializeEvent(0, 1034503600, 1034502500, 1034500738);
    $InitializeEvent(0, 1034502610);
    $InitializeEvent(0, 1034502620);
    $InitializeCommonEvent(0, 90005870, 1034500800, 904502601, 25);
    $InitializeCommonEvent(0, 90005860, 1034500800, 0, 1034500800, 1, 0, 0);
    $InitializeEvent(0, 1034502800);
    $InitializeEvent(0, 1034502801);
    $InitializeEvent(0, 1034502804);
    $InitializeEvent(0, 1034502802);
    $InitializeEvent(0, 1034502803);
    $InitializeCommonEvent(0, 90005300, 1035510200, 1034500200, 40200, 0, 0);
    $InitializeCommonEvent(0, 90005525, 1034500620, 1034501620);
    $InitializeCommonEvent(0, 90005525, 1034500621, 1034501621);
    $InitializeEvent(0, 1034502580);
    $InitializeEvent(0, 1034502510);
    $InitializeCommonEvent(0, 90005501, 1034500510, 1034500511, 0, 1034501510, 1034501511, 1034501512, 1034500512);
    $InitializeCommonEvent(0, 900005590, 6953, 1034501601, 1034508601);
    $InitializeCommonEvent(0, 90005704, 1034500705, 1034509258, 3460, 1034502711, 3);
    $InitializeCommonEvent(0, 90005703, 1034500705, 3461, 3462, 1034502711, 1034509258, 3460, 3463, -1);
    $InitializeCommonEvent(0, 90005702, 1034500705, 3463, 3460, 3463);
    $InitializeEvent(0, 1034503705, 1034500705);
    $InitializeEvent(0, 1034503706);
    $InitializeEvent(0, 1034503707);
    $InitializeEvent(0, 1034500730, 1034500710, 1034501710);
    $InitializeCommonEvent(0, 90005704, 1034500710, 3743, 3740, 1034509401, 3);
    $InitializeCommonEvent(0, 90005707, 1034500710, 3741, 3742, 1034509401, 1034500738, 3740, 3743, 0, 20003, 1034502742, 1034502743);
    $InitializeCommonEvent(0, 90005709, 1034500710, 905, 603000);
    $InitializeCommonEvent(0, 90005709, 1034500710, 960, 603050);
    $InitializeCommonEvent(0, 90005708, 1034500710, 3740, 0);
    $InitializeEvent(0, 1034500731);
    $InitializeEvent(0, 1034500732, 1034500710);
    $InitializeEvent(0, 1034500733, 1034500710);
    $InitializeEvent(0, 1034500734);
    $InitializeEvent(0, 1034500735);
    $InitializeEvent(0, 1034500710, 1034500720);
    $InitializeEvent(0, 1034500700, 1034500740);
    $InitializeEvent(0, 1034500701, 1034500741, 1034500742, 1034500743, 1034500744, 1034500745);
    $InitializeCommonEvent(0, 90005702, 1034500741, 3603, 3600, 3603);
    $InitializeEvent(0, 1034500702, 1034500741);
    $InitializeEvent(0, 1034500715, 1034500700);
    $InitializeEvent(0, 1034500716, 1034500701);
    $InitializeCommonEvent(0, 90005704, 1034500701, 3561, 3560, 1034509301, 3);
    $InitializeCommonEvent(0, 90005707, 1034500701, 3561, 3562, 1034509301, 3563, 3560, 3563, 0, 90201, 1034502722, 1034502723);
    $InitializeCommonEvent(0, 90005709, 1034500701, 905, 603001);
    $InitializeCommonEvent(0, 90005709, 1034500701, 200, 603051);
    $InitializeEvent(0, 1034500717, 1034500703);
    $InitializeEvent(0, 1034500718, 2);
    $InitializeEvent(0, 1034500719);
    $InitializeCommonEvent(0, 90005773, 1034509347);
    $InitializeEvent(0, 1034500712, 1034500704, 1034500715, 1034500716, 1034500717, 1034500718);
    $InitializeEvent(0, 1034500713, 1034500719);
    $InitializeEvent(0, 1034500714, 1034500725);
    $InitializeCommonEvent(0, 90005750, 1034501700, 4110, 101480, 400148, 400148, 3569, 0);
    $InitializeEvent(0, 1034503740);
});

// プリコンストラクタ -- preconstructor
$Event(50, Default, function() {
    SetCharacterBackreadState(1034500700, true);
    SetCharacterBackreadState(1034500701, true);
    SetCharacterBackreadState(1034500703, true);
    SetCharacterBackreadState(1034500704, true);
    SetCharacterBackreadState(1034500705, true);
    SetCharacterBackreadState(1034500710, true);
    SetCharacterBackreadState(1034500715, true);
    SetCharacterBackreadState(1034500716, true);
    SetCharacterBackreadState(1034500717, true);
    SetCharacterBackreadState(1034500718, true);
    SetCharacterBackreadState(1034500719, true);
    SetCharacterBackreadState(1034500720, true);
    SetCharacterBackreadState(1034500725, true);
    SetCharacterBackreadState(1034500740, true);
    SetCharacterBackreadState(1034500741, true);
    SetCharacterBackreadState(1034500742, true);
    SetCharacterBackreadState(1034500743, true);
    SetCharacterBackreadState(1034500744, true);
    SetCharacterBackreadState(1034500745, true);
    EnableAssetInvunerability(1034501710);
    $InitializeEvent(0, 1034500519);
});

// A save protection flag set once the player loads into chapel of anticipation for the first time
// 10010069: Reserved for RAWR
const SaveProtectionFlag = 10010069;

// キャララグドール化_XX -- Character ragdollization_XX
$Event(1034502340, Restart, function(chrEntityId) {
    ForceCharacterDeath(chrEntityId, true);
});

// 梯子登録 -- ladder registration
$Event(1034502580, Default, function() {
    RegisterLadder(1034500580, 1034500581, 1034501580);
});

// エレベータイベント起動 -- Elevator event activation
$Event(1034502510, Restart, function() {
    $InitializeCommonEvent(0, 90005500, 1034500510, 1034500511, 0, 1034501510, 1034501511, 1034503511, 1034501512, 1034503512, 1034502511, 1034502512, 1034500512, 1034500513, 0);
});

// エレベーター初期フラグ -- Elevator initial flag
$Event(1034500519, Default, function() {
    EndIf(ThisEventSlot());
    SetEventFlagID(1034500510, OFF);
    SetThisEventSlot(ON);
});

// 攻撃禁止エリア設定 -- Attack prohibited area setting
$Event(1034503600, Restart, function(areaEntityId, eventFlagId) {
    DisableNetworkSync();
    WaitFor(InArea(20000, areaEntityId) && EventFlag(eventFlagId));
    SetSpEffect(20000, 9621);
    WaitFixedTimeSeconds(0.1);
L0:
    WaitFor(!InArea(20000, areaEntityId) || !EventFlag(eventFlagId));
    WaitFixedTimeSeconds(0.1);
    ClearSpEffect(20000, 9621);
    RestartEvent();
});

// ラニ塔囲みアセットイベント -- Rani Tower Surrounding Asset Event
$Event(1034502610, Restart, function() {
    DisableAsset(1034501610);
    EndIf(!PlayerIsInOwnWorld());
    EndIf(EventFlag(1034500737));
    WaitFor(PlayerIsInOwnWorld() && EventFlag(1034500738) && !EventFlag(1034500737));
    if (!EventFlag(1034500736)) {
        SetPlayerRespawnPoint(1034502610);
        SaveRequest();
        SetEventFlagID(1034500736, ON);
    }
    SetSpEffect(10000, 4280);
    SetSpEffect(10000, 4282);
    SetSpEffect(10000, 514);
    DisableCharacter(1034505610);
    EnableAsset(1034501610);
    WaitFor(!EventFlag(1034500738) || EventFlag(1034500737));
    SetSpEffect(10000, 4281);
    SetSpEffect(10000, 4283);
    ClearSpEffect(10000, 514);
    EnableCharacter(1034505610);
    DisableAsset(1034501610);
});

// ラニ塔前オオカミイベント -- Rani tower wolf event
$Event(1034502620, Restart, function() {
    EndIf(!EventFlag(3617));
    WaitFor(EventFlag(3617));
    DisableCharacter(1034505610);
    WaitFixedTimeSeconds(1);
    RestartEvent();
});

// ワイバーン特殊効果設定 -- Wyvern special effect settings
$Event(1034502800, Restart, function() {
    EndIf(EventFlag(1034500800));
    SetSpEffect(1034500800, 10247);
});

// ワイバーン撤退イベント -- Wyvern withdrawal event
$Event(1034502801, Restart, function() {
    EndIf(EventFlag(1034500800));
    EndIf(CharacterHasSpEffect(1034500800, 10207));
    EnableCharacterImmortality(1034500800);
    WaitFor(HPRatio(1034500800) < 0.5);
    WaitFixedTimeSeconds(0.5);
    if (HPRatio(1034500800) >= 0.5) {
        RestartEvent();
    }
    EnableCharacterInvincibility(1034500800);
    RequestCharacterAIReplan(1034500800);
    ForceAnimationPlayback(1034500800, 20009, false, false, false);
    EndIf(CharacterHasSpEffect(1034500800, 10207));
    WaitFixedTimeSeconds(1);
    RestartEvent();
});

// ワイバーン既に二回目倒されていたら消す処理 -- Process to erase the Wyvern if it has already been defeated for the second time
$Event(1034502802, Restart, function() {
    EndIf(EventFlag(1034500800));
    WaitFor(EventFlag(1034420800));
    WaitFor(cond);
    DisableCharacter(1034500800);
    SetEventFlagID(1034500800, ON);
});

// ワイバーン飛行特殊効果設定 -- Wyvern flight special effects setting
$Event(1034502803, Restart, function() {
    DisableNetworkSync();
    EndIf(EventFlag(1034500800));
    WaitFor(InArea(1034500800, 1034502800));
    SetSpEffect(1034500800, 10285);
    WaitFixedTimeSeconds(1);
    RestartEvent();
});

// ワイバーン撤退時無効化するイベント -- Event to be disabled when Wyvern retreats
$Event(1034502804, Restart, function() {
    EndIf(EventFlag(1034500800));
    WaitFor(HPRatio(1034500800) < 0.5 && CharacterHasSpEffect(1034500800, 10207));
    WaitFixedTimeSeconds(4.7);
    SetEventFlagID(1034500800, ON);
    DisableCharacter(1034500800);
});

// NPC216狼頭の戦士_NPC初期化イベント_顔合わせ幻影 -- NPC216 Wolf-Headed Warrior_NPC Initialization Event_Face-to-face Illusion
$Event(1034500700, Restart, function(chrEntityId) {
    DisableNetworkSync();
    WaitFixedTimeFrames(1);
    if (PlayerIsInOwnWorld()) {
    }
L19:
    DisableCharacterCollision(chrEntityId);
    if (!EventFlag(3609)) {
        DisableCharacter(chrEntityId);
        SetCharacterBackreadState(chrEntityId, true);
        WaitFor(EventFlag(3609));
        RestartEvent();
    }
L9:
    SetCharacterBackreadState(chrEntityId, false);
    EnableCharacter(chrEntityId);
    EnableCharacterImmortality(chrEntityId);
    ForceAnimationPlayback(chrEntityId, 930010, false, false, false);
    Goto(L20);
L20:
    WaitFor(!EventFlag(3609));
    RestartEvent();
});

// NPC216狼頭の戦士_NPC初期化イベント_気が狂った -- NPC216 Wolf-headed Warrior_NPC initialization event_crazy
$Event(1034500701, Restart, function(chrEntityId, chrEntityId2, chrEntityId3, chrEntityId4, chrEntityId5) {
    DisableNetworkSync();
    WaitFixedTimeFrames(1);
    if (PlayerIsInOwnWorld()) {
    }
L19:
    if (!EventFlag(3617)) {
        DisableCharacter(chrEntityId);
        SetCharacterBackreadState(chrEntityId, true);
        DisableCharacter(chrEntityId2);
        SetCharacterBackreadState(chrEntityId2, true);
        DisableCharacter(chrEntityId3);
        SetCharacterBackreadState(chrEntityId3, true);
        DisableCharacter(chrEntityId4);
        SetCharacterBackreadState(chrEntityId4, true);
        DisableCharacter(chrEntityId5);
        SetCharacterBackreadState(chrEntityId5, true);
        WaitFor(EventFlag(3617));
        RestartEvent();
    }
L17:
    SetCharacterBackreadState(chrEntityId2, false);
    EnableCharacter(chrEntityId2);
    ForceAnimationPlayback(chrEntityId2, 30001, false, false, false);
    SetCharacterBackreadState(chrEntityId3, false);
    EnableCharacter(chrEntityId3);
    ForceAnimationPlayback(chrEntityId3, 30002, false, false, false);
    SetCharacterBackreadState(chrEntityId4, false);
    EnableCharacter(chrEntityId4);
    ForceAnimationPlayback(chrEntityId4, 30002, false, false, false);
    SetCharacterBackreadState(chrEntityId5, false);
    EnableCharacter(chrEntityId5);
    ForceAnimationPlayback(chrEntityId5, 30001, false, false, false);
    GotoIf(L0, EventFlag(3600));
    GotoIf(L1, EventFlag(3601));
    GotoIf(L2, EventFlag(3602));
    GotoIf(L3, EventFlag(3603));
L0:
L1:
L2:
    SetCharacterBackreadState(chrEntityId, false);
    EnableCharacter(chrEntityId);
    SetCharacterTalkRange(chrEntityId, 100);
    SetSpEffect(chrEntityId, 9627);
    ForceAnimationPlayback(chrEntityId, 930013, false, false, false);
    Goto(L20);
L3:
    ForceCharacterTreasure(chrEntityId);
    DisableCharacter(chrEntityId);
    SetCharacterBackreadState(chrEntityId, true);
    Goto(L20);
L20:
    WaitFor(!EventFlag(3617));
    RestartEvent();
});

// NPC216狼頭の戦士_戦闘開始会話 -- NPC216 Wolf Head Warrior_Battle Start Conversation
$Event(1034500702, Restart, function(chrEntityId) {
    EndIf(!PlayerIsInOwnWorld());
    EndIf(EventFlag(3603) && EventFlag(3617));
    WaitFor(CharacterAIState(chrEntityId, AIStateType.Combat));
    SetEventFlagID(1034502700, ON);
    SetSpEffect(chrEntityId, 9644);
});

// NPC316学院の女魔術師_新しい身体_NPC初期化イベント -- NPC316 Academy Female Magician_New Body_NPC Initialization Event
$Event(1034503705, Restart, function(chrEntityId) {
    WaitFixedTimeFrames(1);
    DisableNetworkSync();
    if (PlayerIsInOwnWorld()) {
        if (EventFlag(3460)) {
            SetEventFlagID(1034509253, OFF);
        }
    }
L19:
    if (!(EventFlag(3465) || EventFlag(3466))) {
        DisableCharacter(chrEntityId);
        SetCharacterBackreadState(chrEntityId, true);
        WaitFor(EventFlag(3465) || EventFlag(3466));
        RestartEvent();
    }
L6:
    GotoIf(L1, !EventFlag(1034509256));
    GotoIf(L1, EventFlag(3460));
    GotoIf(L2, EventFlag(3461));
    GotoIf(L4, EventFlag(3463));
L1:
    EnableCharacter(chrEntityId);
    SetCharacterBackreadState(chrEntityId, false);
    if (EventFlag(1034509256)) {
        if (PlayerIsInOwnWorld()) {
            SetEventFlagID(1034509258, OFF);
        }
        ForceAnimationPlayback(chrEntityId, 90100, false, false, false);
    }
    if (!EventFlag(1034509256)) {
        if (PlayerIsInOwnWorld()) {
            SetEventFlagID(1034509258, ON);
        }
        ForceAnimationPlayback(chrEntityId, 90103, false, false, false);
    }
    Goto(L20);
L2:
    EnableCharacter(chrEntityId);
    SetCharacterBackreadState(chrEntityId, false);
    SetCharacterTeamType(chrEntityId, TeamType.HostileNPC);
    Goto(L20);
L4:
    DisableCharacter(chrEntityId);
    SetCharacterBackreadState(chrEntityId, true);
    ForceCharacterTreasure(chrEntityId);
    Goto(L20);
L20:
    WaitFor(!EventFlag(3465) && !EventFlag(3466));
    RestartEvent();
});

// NPC316学院の女魔術師_死亡台詞再生処理 -- NPC316 Academy Female Magician_Death line playback processing
$Event(1034503706, Restart, function() {
    EndIf(EventFlag(3463));
    EndIf(!PlayerIsInOwnWorld());
    WaitFor(PlayerIsInOwnWorld() && CharacterHPValue(1034500705) == 0);
    EnableCharacterDefaultBackread(1034500705);
    WaitFor(ElapsedSeconds(20));
    DisableCharacterDefaultBackread(1034500705);
});

// NPC316学院の女魔術師_NPCタイプ切替 -- NPC316 Female magician of the academy_NPC type switching
$Event(1034503707, Restart, function() {
    EndIf(EventFlag(1034509256));
    SetCharacterTeamType(1034500705, TeamType.Disabled);
    WaitForEventFlag(ON, TargetEventFlagType.EventFlag, 1034509256);
    SetCharacterTeamType(1034500705, TeamType.FriendlyNPC);
    BatchSetNetworkconnectedEventFlags(3460, 3463, OFF);
    SetNetworkconnectedEventFlagID(3460, ON);
    EndEvent();
});

// NPC224爺や_NPC初期化イベント_顔合わせ幻影 -- NPC224 Grandpa_NPC initialization event_Face meeting illusion
$Event(1034500710, Restart, function(chrEntityId) {
    DisableNetworkSync();
    WaitFixedTimeFrames(1);
    if (PlayerIsInOwnWorld()) {
    }
L19:
    DisableCharacterCollision(chrEntityId);
    if (!EventFlag(3766)) {
        DisableCharacter(chrEntityId);
        SetCharacterBackreadState(chrEntityId, true);
        EnableCharacterImmortality(chrEntityId);
        WaitFor(EventFlag(3766));
        RestartEvent();
    }
L6:
    SetCharacterBackreadState(chrEntityId, false);
    EnableCharacter(chrEntityId);
    ForceAnimationPlayback(chrEntityId, 930017, false, false, false);
    Goto(L20);
L20:
    WaitFor(!EventFlag(3766));
    RestartEvent();
});

// NPC307傀儡師_NPC初期化イベント_傀儡部屋汎用 -- NPC307 Puppeteer_NPC initialization event_Puppet room general purpose
$Event(1034500712, Restart, function(chrEntityId, chrEntityId2, chrEntityId3, chrEntityId4, chrEntityId5) {
    DisableNetworkSync();
    WaitFixedTimeFrames(1);
    if (PlayerIsInOwnWorld()) {
    }
L19:
    EnableCharacter(chrEntityId);
    EnableCharacter(chrEntityId2);
    EnableCharacter(chrEntityId3);
    EnableCharacter(chrEntityId4);
    EnableCharacter(chrEntityId5);
    SetCharacterBackreadState(chrEntityId, false);
    SetCharacterBackreadState(chrEntityId2, false);
    SetCharacterBackreadState(chrEntityId3, false);
    SetCharacterBackreadState(chrEntityId4, false);
    SetCharacterBackreadState(chrEntityId5, false);
    EnableCharacterImmortality(chrEntityId);
    EnableCharacterImmortality(chrEntityId2);
    EnableCharacterImmortality(chrEntityId3);
    EnableCharacterImmortality(chrEntityId4);
    EnableCharacterImmortality(chrEntityId5);
    ForceAnimationPlayback(chrEntityId, 930002, false, false, false);
    ForceAnimationPlayback(chrEntityId2, 930010, false, false, false);
    ForceAnimationPlayback(chrEntityId3, 90101, false, false, false);
    ForceAnimationPlayback(chrEntityId4, 90101, false, false, false);
    ForceAnimationPlayback(chrEntityId5, 90101, false, false, false);
    EndEvent();
});

// NPC307傀儡師_NPC初期化イベント_傀儡部屋ネフェリ -- NPC307 Puppeteer_NPC initialization event_Puppet room Nefeli
$Event(1034500713, Restart, function(chrEntityId) {
    DisableNetworkSync();
    WaitFixedTimeFrames(1);
    if (PlayerIsInOwnWorld()) {
    }
L19:
    if (!EventFlag(4230)) {
        DisableCharacter(chrEntityId);
        SetCharacterBackreadState(chrEntityId, true);
        WaitFor(EventFlag(4230));
        RestartEvent();
    }
L10:
    EnableCharacter(chrEntityId);
    SetCharacterBackreadState(chrEntityId, false);
    EnableCharacterImmortality(chrEntityId);
    ForceAnimationPlayback(chrEntityId, 90101, false, false, false);
    WaitFor(!EventFlag(4230));
    RestartEvent();
});

// NPC307傀儡師_NPC初期化イベント_傀儡部屋糞喰い -- NPC307 Puppeteer_NPC initialization event_Puppet room shit eating
$Event(1034500714, Restart, function(chrEntityId) {
    DisableNetworkSync();
    WaitFixedTimeFrames(1);
    if (PlayerIsInOwnWorld()) {
    }
L19:
    if (!EventFlag(4251)) {
        DisableCharacter(chrEntityId);
        SetCharacterBackreadState(chrEntityId, true);
        WaitFor(EventFlag(4251));
        RestartEvent();
    }
L11:
    EnableCharacter(chrEntityId);
    SetCharacterBackreadState(chrEntityId, false);
    EnableCharacterImmortality(chrEntityId);
    ForceAnimationPlayback(chrEntityId, 90101, false, false, false);
    WaitFor(!EventFlag(4251));
    RestartEvent();
});

// NPC307傀儡師_NPC初期化イベント_顔合わせ幻影 -- NPC307 Puppeteer_NPC initialization event_Meeting illusion
$Event(1034500715, Restart, function(chrEntityId) {
    DisableNetworkSync();
    WaitFixedTimeFrames(1);
    if (PlayerIsInOwnWorld()) {
    }
L19:
    DisableCharacterCollision(chrEntityId);
    if (!EventFlag(3566)) {
        DisableCharacter(chrEntityId);
        SetCharacterBackreadState(chrEntityId, true);
        WaitFor(EventFlag(3566));
        RestartEvent();
    }
L6:
    EnableCharacter(chrEntityId);
    SetCharacterBackreadState(chrEntityId, false);
    EnableCharacterImmortality(chrEntityId);
    ForceAnimationPlayback(chrEntityId, 90100, false, false, false);
    Goto(L20);
L20:
    WaitFor(!EventFlag(3566));
    RestartEvent();
});

// NPC307傀儡師_NPC初期化イベント_セルブスの塔 -- NPC307 Puppet Master_NPC Initialization Event_Tower of Serbs
$Event(1034500716, Restart, function(chrEntityId) {
    DisableNetworkSync();
    WaitFixedTimeFrames(1);
    if (PlayerIsInOwnWorld()) {
        if (EventFlag(3560)) {
            SetEventFlagID(1034509302, OFF);
        }
        if (EventFlag(1034509346)) {
            if (EventFlag(1034509328)) {
                IncrementEventValue(1034509339, 3, 7);
            }
        }
        if (EventFlag(1034509346)) {
            if (EventFlag(1034509336)) {
                IncrementEventValue(1034509342, 3, 7);
            }
        }
        SetEventFlagID(1034509346, OFF);
    }
L19:
    GotoIf(L7, EventFlag(3567));
    GotoIf(L8, EventFlag(3568));
    DisableCharacter(chrEntityId);
    SetCharacterBackreadState(chrEntityId, true);
    WaitFor(AnyBatchEventFlags(3567, 3568));
    RestartEvent();
L7:
L8:
    GotoIf(L0, EventFlag(3560));
    GotoIf(L1, EventFlag(3561));
L0:
    EnableCharacter(chrEntityId);
    SetCharacterBackreadState(chrEntityId, false);
    EnableCharacterImmortality(chrEntityId);
    ForceAnimationPlayback(chrEntityId, 90100, false, false, false);
    Goto(L20);
L1:
    DisableCharacter(chrEntityId);
    SetCharacterBackreadState(chrEntityId, true);
    Goto(L20);
L20:
    WaitFor(!AnyBatchEventFlags(3567, 3568));
    RestartEvent();
});

// NPC307傀儡師_NPC初期化イベント_ラニに呪われた -- NPC307 Puppeteer_NPC initialization event_Cursed by Rani
$Event(1034500717, Restart, function(chrEntityId) {
    DisableNetworkSync();
    WaitFixedTimeFrames(1);
    if (PlayerIsInOwnWorld()) {
    }
L19:
    if (!EventFlag(3569)) {
        DisableCharacter(chrEntityId);
        SetCharacterBackreadState(chrEntityId, true);
        WaitFor(EventFlag(3569));
        RestartEvent();
    }
L9:
L4:
    EnableCharacter(chrEntityId);
    SetCharacterBackreadState(chrEntityId, false);
    EnableCharacterImmortality(chrEntityId);
    ForceAnimationPlayback(chrEntityId, 90101, false, false, false);
    Goto(L20);
L20:
    WaitFor(!EventFlag(3569));
    RestartEvent();
});

// NPC307傀儡師_X個以上傀儡購入 -- NPC307 Puppeteer_Purchase more than X puppets
$Event(1034500718, Restart, function(countThreshold) {
    EndIf(!PlayerIsInOwnWorld());
    EndIf(EventFlag(1034509345));
    WaitFor(CountEventFlags(TargetEventFlagType.EventFlag, 130000, 130100) >= countThreshold);
    SetEventFlagID(1034509345, ON);
});

// NPC307傀儡師_高度な魔術を学んだ -- NPC307 Puppeteer_Learned advanced magic
$Event(1034500719, Restart, function() {
    EndIf(!PlayerIsInOwnWorld());
    WaitFor(!EventFlag(1034502726));
    if (!EventFlag(120790)) {
        flag |= EventFlag(120790);
    }
    if (!EventFlag(120800)) {
        flag |= EventFlag(120800);
    }
    if (!EventFlag(120810)) {
        flag |= EventFlag(120810);
    }
    if (!EventFlag(120820)) {
        flag |= EventFlag(120820);
    }
    if (!EventFlag(120830)) {
        flag |= EventFlag(120830);
    }
    if (!EventFlag(120840)) {
        flag |= EventFlag(120840);
    }
    flag |= EventFlag(6000);
    WaitFor(flag);
    SetEventFlagID(1034502726, ON);
    RestartEvent();
});

// NPC106ラニ_NPC初期化イベント_ラニの塔 -- NPC106 Rani_NPC initialization event_Rani's Tower
$Event(1034500730, Restart, function(chrEntityId, assetEntityId) {
    DisableNetworkSync();
    WaitFixedTimeFrames(1);
    if (PlayerIsInOwnWorld()) {
        if (EventFlag(3740)) {
            SetEventFlagID(1034509403, OFF);
        }
        if (EventFlag(1034509429)) {
            SetNetworkconnectedEventFlagID(1034502745, ON);
        }
        SetNetworkconnectedEventFlagID(1034502748, OFF);
        if (EventFlag(1051369358) && EventFlag(9410) && !EventFlag(9412)) {
            SetNetworkconnectedEventFlagID(1034502748, ON);
        }
    }
L19:
    GotoIf(L7, EventFlag(3747) && !EventFlag(1034502748));
    GotoIf(L8, EventFlag(3748));
    DisableCharacter(chrEntityId);
    SetCharacterBackreadState(chrEntityId, true);
    DisableAssetInvunerability(assetEntityId);
    WaitFor(EventFlag(3748) || (EventFlag(3747) && !EventFlag(1034502748)));
    RestartEvent();
L7:
    GotoIf(L0, EventFlag(3740));
    GotoIf(L1, EventFlag(3741));
L0:
    EnableCharacter(chrEntityId);
    SetCharacterBackreadState(chrEntityId, false);
    EnableCharacterImmortality(chrEntityId);
    RequestAssetRestoration(assetEntityId);
    EnableAssetInvunerability(assetEntityId);
    if (PlayerIsInOwnWorld()) {
        if (!EventFlag(1034509416)) {
            if (EventFlag(1034509418)) {
                SetCharacterTeamType(chrEntityId, TeamType.Disabled);
            }
        }
    }
L19:
    ForceAnimationPlayback(chrEntityId, 930000, false, false, false);
    Goto(L20);
L1:
    DisableCharacter(chrEntityId);
    SetCharacterBackreadState(chrEntityId, true);
    RequestAssetRestoration(assetEntityId);
    EnableAssetInvunerability(assetEntityId);
    Goto(L20);
L20:
    WaitFor(!(EventFlag(3747) && !EventFlag(1034502748)));
    RestartEvent();
L8:
    GotoIf(L0, EventFlag(3740));
    GotoIf(L1, EventFlag(3741));
L0:
    EnableCharacter(chrEntityId);
    SetCharacterBackreadState(chrEntityId, false);
    RequestAssetRestoration(assetEntityId);
    EnableAssetInvunerability(assetEntityId);
    EnableCharacterImmortality(chrEntityId);
    if (!EventFlag(1034509429)) {
        ForceAnimationPlayback(chrEntityId, 930004, false, false, false);
    } else {
        ForceAnimationPlayback(chrEntityId, 930000, false, false, false);
    }
    Goto(L20);
L1:
    DisableCharacter(chrEntityId);
    SetCharacterBackreadState(chrEntityId, true);
    RequestAssetRestoration(assetEntityId);
    EnableAssetInvunerability(assetEntityId);
    Goto(L20);
L20:
    WaitFor(!EventFlag(3748));
    RestartEvent();
});

// NPC106ラニ_リアルタイム状態遷移_ラニの塔 -- NPC106 Rani_Real-time state transition_Rani's Tower
$Event(1034500731, Restart, function() {
    EndIf(!PlayerIsInOwnWorld());
    EndIf(EventFlag(1034509419));
    WaitFor(EntityInRadiusOfEntity(20000, 1034500710, 10, 1));
    SetEventFlagID(1034509419, ON);
    SetEventFlagID(3758, ON);
});

// NPC106 Ranni: introductory meeting begins
$Event(1034500732, Restart, function(chrEntityId) {
    EndIf(!PlayerIsInOwnWorld());

    // RAWR-created saves skip this meeting entirely.
    EndIf(EventFlag(SaveProtectionFlag));

    EndIf(EventFlag(1034509410));

    WaitFor(
        EventFlag(1034509410)
            || EventFlag(SaveProtectionFlag)
    );

    EndIf(EventFlag(SaveProtectionFlag));

    if (!EventFlag(9130)) {
        SetEventFlagID(1034509412, ON);
    }

    SetEventFlagID(3618, ON);
    SetEventFlagID(3778, ON);
    SetEventFlagID(3578, ON);
    SetCharacterTeamType(chrEntityId, TeamType.Disabled);
    SetNetworkconnectedEventFlagID(1034500738, ON);
    SendAllPhantomsHome();
});

// NPC106ラニ_リアルタイム状態遷移_顔合わせ終了 -- NPC106 Rani_Real-time state transition_Meeting finished
$Event(1034500733, Restart, function(chrEntityId) {
    EndIf(!PlayerIsInOwnWorld());
    EndIf(EventFlag(1034509416));
    if (EventFlag(1034509417)) {
        WaitFixedTimeSeconds(0.1);
        SetEventFlagID(1034509416, ON);
        SetEventFlagID(3758, ON);
    }
L0:
    WaitFor(EventFlag(1034509416));
    SetEventFlagID(3618, ON);
    SetEventFlagID(3778, ON);
    SetEventFlagID(3578, ON);
    SetCharacterTeamType(chrEntityId, TeamType.FriendlyNPC);
    SetNetworkconnectedEventFlagID(1034500738, OFF);
    SetNetworkconnectedEventFlagID(1034500739, ON);
});

// NPC106ラニ_顔合わせ完了 -- NPC106 Rani_Meeting completed
$Event(1034500734, Restart, function() {
    EndIf(!PlayerIsInOwnWorld());
    EndIf(EventFlag(1034509417));
    WaitFor(
        EventFlag(1034509306)
            && EventFlag(1034509358)
            && (EventFlag(1034509205) || !EventFlag(1034509412)));
    SetEventFlagID(1034509417, ON);
});

// NPC106ラニ_リアルタイム状態遷移_薬を飲ませようとした -- NPC106 Rani_Real-time state transition_Tried to give medicine
$Event(1034500735, Restart, function() {
    EndIf(!PlayerIsInOwnWorld());
    EndIf(EventFlag(1034509424));
    WaitFor(EventFlag(1034509424));
    SetEventFlagID(3578, ON);
});

// NPC106ラニ_篝火会話④再生許可コントロール -- NPC106 Rani_Bonfire conversation ④ Playback permission control
$Event(1034503740, Restart, function() {
    EndIf(!PlayerIsInOwnWorld());
    WaitFor(EntityInRadiusOfEntity(10000, 1034500711, 3, 1));
    SetEventFlagID(12012713, ON);
    WaitFor(!EntityInRadiusOfEntity(10000, 1034500711, 3, 1));
    SetEventFlagID(12012713, OFF);
    RestartEvent();
});
