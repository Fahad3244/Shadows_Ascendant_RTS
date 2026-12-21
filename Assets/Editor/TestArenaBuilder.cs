using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static partial class TestArenaBuilder
{
    private const float Gap = 140f;

    private static Transform _root;
    private static float _playerY = 0.1f;
    private static float _groundY = 0.72f;
    private static Bounds _groundBounds;
    private static bool _hasGround;
    private static EnemyData _dummy, _weak, _brute, _killer, _tank, _hunter;
    private static EnemyData _mini, _boss;
    private static EnemyData _critter, _critterTest;
    private static AttachmentSettings _attachCritter;
    private static readonly List<Transform> Spawns = new List<Transform>();
    private static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
    private static readonly Dictionary<int, AttachmentSettings> AttachBySlots = new Dictionary<int, AttachmentSettings>();
    private static AttachmentSettings _attachPlayer;

    private static readonly string[] OldNames =
    {
        "Enemies", "GoldMine", "GoldMine (1)", "Waypoint", "Waypoint (1)",
        "TestObject", "TestObject (1)", "TestObject (2)", "TestObject_Breakable", "TestObject_Barrel",
        "TestObject_Fence", "TestObject_Barricade", "TestGold", "TestGear", "TestGear (1)", "TestPotion",
        "Interactable", "Movable", "Retrievable", "RetrieveDestination",
        "Blockade (1)", "Blockade (2)", "Blockade (3)", "Blockade (4)"
    };

    [MenuItem("Tools/Test Arena/Build Arena")]
    public static void Build()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!EditorUtility.DisplayDialog("Test Arena",
            "This changes the open scene (" + scene.name + "): it disables the old test objects and Flora, and builds the arena. " +
            "Duplicate the scene first if you want to keep the original. Continue?", "Build", "Cancel")) return;

        Mats.Clear();
        Spawns.Clear();

        GameObject oldArena = GameObject.Find("TestArena");
        if (oldArena != null) UnityEngine.Object.DestroyImmediate(oldArena);

        EnsureFolder("Assets/TestArena");
        EnsureFolder("Assets/TestArena/Materials");

        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) player = GameObject.Find("Player");
        if (player != null) _playerY = player.transform.position.y;
        _hasGround = false;
        GameObject groundGo = GameObject.Find("World/Ground");
        if (groundGo != null)
        {
            Renderer gr = groundGo.GetComponent<Renderer>();
            if (gr != null)
            {
                _groundY = gr.bounds.max.y;
                _groundBounds = gr.bounds;
                _hasGround = true;
                Debug.Log("[TestArena] Ground x " + gr.bounds.min.x.ToString("F0") + ".." + gr.bounds.max.x.ToString("F0") +
                          "  z " + gr.bounds.min.z.ToString("F0") + ".." + gr.bounds.max.z.ToString("F0"));
            }
        }

        _dummy = MakeEnemyData("EnemyData_Dummy", 600f, 0f, 0.5f, 1f, 1.5f, 1f);
        _weak = MakeEnemyData("EnemyData_Weak", 150f, 3f, 8f, 2f, 0.8f, 3.5f);
        _brute = MakeEnemyData("EnemyData_Brute", 500f, 30f, 8f, 2f, 0.7f, 3.5f);
        _killer = MakeEnemyData("EnemyData_Killer", 100f, 200f, 10f, 1f, 0.3f, 3.5f);
        _tank = MakeEnemyData("EnemyData_Tank", 5000f, 0f, 0.5f, 0f, 1.5f, 1f);
        _hunter = MakeEnemyData("EnemyData_Hunter", 800f, 10f, 10f, 1f, 1.2f, 3.5f);
        _mini = MakeEnemyData("EnemyData_Miniboss", 1500f, 40f, 10f, 1f, 1.2f, 3.5f);
        _boss = MakeEnemyData("EnemyData_Boss", 3000f, 60f, 12f, 1f, 1.5f, 3.5f);
        _mini.attackRange = 5.5f;
        _boss.attackRange = 7f;
        _mini.category = EnemyCategory.Miniboss;
        _boss.category = EnemyCategory.Boss;
        EditorUtility.SetDirty(_mini);
        EditorUtility.SetDirty(_boss);
        _dummy.passive = true;
        _tank.passive = true;
        EditorUtility.SetDirty(_dummy);
        EditorUtility.SetDirty(_tank);

        _critter = MakeEnemyData("EnemyData_Critter", 30f, 0f, 0f, 5f, 1f, 1.5f);
        _critterTest = MakeEnemyData("EnemyData_CritterTest", 150f, 0f, 0f, 5f, 1f, 1.5f);
        foreach (EnemyData cd in new[] { _critter, _critterTest })
        {
            cd.passive = true;
            cd.category = EnemyCategory.Critter;
            EditorUtility.SetDirty(cd);
        }

        EnsureFolder("Assets/TestArena/Settings");
        AttachBySlots.Clear();
        _attachCritter = MakeAttach("Attach_Critter", 1);
        AttachBySlots[1] = MakeAttach("Attach_Melee", 1);
        AttachBySlots[2] = MakeAttach("Attach_Ranged", 2);
        MakeAttach("Attach_Medic", 2);
        MakeAttach("Attach_Builder", 3);
        AttachBySlots[3] = MakeAttach("Attach_EnemyDemo", 3);
        AttachBySlots[4] = MakeAttach("Attach_EnemyStandard", 4);
        AttachBySlots[5] = MakeAttach("Attach_Miniboss", 5);
        AttachBySlots[6] = MakeAttach("Attach_Boss", 6);
        _attachPlayer = MakeAttach("Attach_Player", 4);
        AssetDatabase.SaveAssets();

        if (player != null)
        {
            PlayerAttachment pa = player.GetComponent<PlayerAttachment>();
            if (pa == null) pa = player.AddComponent<PlayerAttachment>();
            Set<PlayerAttachment>(player, "settings", _attachPlayer);
            Set<PlayerHealthHandler>(player, "maxHealth", 250);
        }

        _root = new GameObject("TestArena").transform;

        BuildHub();
        BuildS1();
        BuildS2();
        BuildS3();
        BuildS4();
        BuildS5();
        BuildS6();
        BuildS7();
        BuildS8();
        BuildS9();

        GameObject helpPanel, hintPanel;
        TextMeshProUGUI hintLabel;
        BuildHud(out helpPanel, out hintPanel, out hintLabel);

        GameObject g = new GameObject("TestArenaHelper");
        g.transform.SetParent(_root, false);
        TestArenaHelper helper = g.AddComponent<TestArenaHelper>();
        helper.player = player != null ? player.transform : null;
        helper.swarm = UnityEngine.Object.FindObjectOfType<SwarmController>();
        helper.spawns = Spawns.ToArray();
        helper.helpPanel = helpPanel;
        EditorUtility.SetDirty(helper);
        ArenaHintDisplay hint = g.AddComponent<ArenaHintDisplay>();
        hint.player = helper.player;
        hint.label = hintLabel;
        hint.panel = hintPanel;
        EditorUtility.SetDirty(hint);

        ArchiveOldContent();
        PrepareScene();

        if (player != null && Spawns.Count > 0) player.transform.position = Spawns[0].position;

        EditorSceneManager.MarkSceneDirty(scene);
        if (!string.IsNullOrEmpty(scene.path))
        {
            EditorSceneManager.SaveScene(scene);
            List<EditorBuildSettingsScene> list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            bool found = false;
            foreach (EditorBuildSettingsScene s in list)
                if (s.path == scene.path) { s.enabled = true; found = true; }
            if (!found) list.Add(new EditorBuildSettingsScene(scene.path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        TryBake();
        EditorUtility.DisplayDialog("Test Arena",
            "Arena built. If a NavMesh bake progress bar appears, wait for it to finish, then press Ctrl+S. Then press Play and press F2.", "OK");
    }

    // ---------------------------------------------------------------- stations

    private static void BuildHub()
    {
        Transform hub = Station("Hub", 0f, 0f, "HUB",
            "Walk to a station with its F key. Stand on a green pad to read what to test.\n" +
            "F2 Targeting   F3 Sweep   F4 Hostiles   F5 Carry + Waypoints\n" +
            "F6 Breakables   F7 Pickups   F8 Failures   F9 Combat   F10 Overthrow + Charge\n" +
            "F1 back to Hub   F12 reset the station   H hide controls   G combat debug panel");
        Disc(hub, "HubDisc", 0f, -27f, 3f, new Color(0.3f, 0.6f, 1f));
    }

    private static void BuildS1()
    {
        Transform st = Station("S1_Targeting", -Gap, Gap, "S1  TARGETING",
            "How troops choose targets. Walk to a green pad and read the hint.");

        Lane(st, -45f, "S1-A  ENEMY FIRST",
            "TAP left-click sends 1 troop, HOLD sends all.\nEXPECT: troops ignore the closer crate and attack the ENEMY first. When the enemy dies they take the crate.");
        Breakable(st, "S1A_Crate", -45f, -9f, false, 400f);
        AddEnemy(st, "S1A_Enemy", -45f, -3f, _dummy);

        Lane(st, -15f, "S1-B  SCAN WHILE MOVING",
            "TAP left-click.\nEXPECT: the troop starts toward the crate. The enemy is out of range at first. When it comes into range the troop turns to the ENEMY and attaches there.");
        Breakable(st, "S1B_Crate", -15f, -2f, false, 400f);
        AddEnemy(st, "S1B_Enemy", -3f, 0f, _dummy);

        Lane(st, 15f, "S1-C  CHOSEN TARGET",
            "Press Z until the crate (far) has an outline, then TAP left-click. Press X to clear the target.\nEXPECT: troops walk past the closer enemy and go ONLY to the chosen crate. After X, a new dispatch goes to the enemy.");
        AddEnemy(st, "S1C_Enemy", 15f, -8f, _dummy);
        Breakable(st, "S1C_Crate", 15f, 5f, false, 400f);

        Lane(st, 45f, "S1-D  NEAREST FIRST + FULL",
            "Press 3 (Melee), then HOLD left-click.\nEXPECT: 3 troops fill the NEAR chest (its number counts down to 0). The other 2 go to the FAR chest.");
        Breakable(st, "S1D_ChestNear", 45f, -8f, true, 400f, 3);
        Breakable(st, "S1D_ChestFar", 45f, 2f, true, 400f, 3);
    }

    private static void BuildS2()
    {
        Transform st = Station("S2_Sweep", 0f, Gap, "S2  SWEEP",
            "Sweep = direct control. Hold LEFT + RIGHT mouse together and move the mouse.");

        Lane(st, -30f, "S2-A  SWEEP IGNORES THINGS",
            "FIRST hold left-click to send the troops out. THEN hold LEFT + RIGHT mouse together and move the mouse through the crates and the enemy.\nEXPECT: troops follow the cursor and do NOT stop for anything on the way. After you release they may pick a nearby target. That is normal. A white ring around you shows your sweep range.");
        Breakable(st, "S2A_CrateL", -33f, -8f, false, 400f);
        Breakable(st, "S2A_CrateR", -27f, -5f, false, 400f);
        Breakable(st, "S2A_CrateM", -30f, -2f, false, 400f);
        AddEnemy(st, "S2A_Enemy", -30f, -4f, _dummy);

        Lane(st, 0f, "S2-B  COMPARE",
            "First TAP or HOLD left-click: troops stop at the crates and the enemy. Hold RIGHT-click to recall. Now SWEEP through the same objects.\nEXPECT: dispatch stops at things, sweep ignores them. DELAYED ROUTE: hold Ctrl, move the cursor to where the route starts, hold LEFT + RIGHT to draw it, release Ctrl to save it (the line turns green). Later, tap Ctrl to send the troops along it, even if they are fighting.");
        Breakable(st, "S2B_CrateL", -3f, -8f, false, 400f);
        Breakable(st, "S2B_CrateR", 3f, -5f, false, 400f);
        Breakable(st, "S2B_CrateM", 0f, -2f, false, 400f);
        AddEnemy(st, "S2B_Enemy", 0f, -4f, _dummy);

        Lane(st, 30f, "S2-C  WALL",
            "FIRST hold left-click to send the troops out. THEN hold LEFT + RIGHT mouse together and sweep the cursor to the far side of the wall.\nEXPECT: troops walk AROUND the wall. Pathfinding detours are normal.");
        Wall(st, "S2C_Wall", 30f, -6f, 14f, 1f);
        Breakable(st, "S2C_Crate", 30f, 6f, false, 400f);
    }

    private static void BuildS3()
    {
        Transform st = Station("S3_Hostiles", Gap, Gap, "S3  HOSTILES",
            "Attach points, front attackers and health symbols. Press 3 (Melee) for 5 troops.");

        Lane(st, -30f, "S3-A  FRONT ATTACK",
            "Press 3 (Melee), press Z to target the enemy, HOLD left-click.\nEXPECT: 2 troops attach in the ring, the others attack from the FRONT. Ring troops show damage 10, front troops 5. This enemy is UNAWARE: troops behind it show 30 (backstab). Press N to stun it for 5 seconds (test key only; stun does not change damage). After about 5 seconds attached, it glows yellow and then throws every attached troop off. Recall troops during the glow to save them.");
        AddEnemy(st, "S3A_Enemy", -30f, -2f, _dummy, 2);

        Lane(st, 0f, "S3-B  SLOT NUMBER + HEALTH BAR",
            "Look at the enemy: no symbol. Press Z: number + health bar appear. Send troops one by one.\nEXPECT: number shows free slots (4 to 0, red at 0). Symbol hides again a few seconds after you clear the target and the troops leave.");
        AddEnemy(st, "S3B_Enemy", 0f, -2f, _dummy, 4);

        Lane(st, 30f, "S3-C  REAL FIGHT",
            "HOLD left-click to send everyone.\nEXPECT: the brute hits hard. Troops die within a few hits (a 'Lost!' message shows) while the rest keep attacking it.");
        AddEnemy(st, "S3C_Enemy", 30f, -2f, _brute, 3);

        Lane(st, 60f, "S3-D  HUMAN PLAYER RULE",
            "The cyan label above the target shows its state. U toggles AWARE / UNAWARE.\nPress Z, press 3, TAP once from the pad (you face its front).\nEXPECT: FRONT BLOCKED, the troop returns, target loses 5 HP, no knockback, no stun. Press U (UNAWARE) and tap: attaches. Walk to its side or back, set AWARE, tap: attaches.");
        GameObject human = Clone("Enemy", st, 60f, -2f, "S3D_HumanPlayer");
        if (human != null)
        {
            EnemyBase eb = human.GetComponent<EnemyBase>();
            if (eb != null) UnityEngine.Object.DestroyImmediate(eb);
            Set<AttachableTarget>(human, "maxAttachSlots", 4);
            Set<AttachableTarget>(human, "settings", AttachFor(4));
            Set<AttachableTarget>(human, "requiredUnitsToMove", 0);
            human.AddComponent<HumanPlayerTarget>();
            human.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        }

        Lane(st, -60f, "S3-E  BLOCKED POINT",
            "Press Z, press 3, HOLD left-click.\nEXPECT: a wall covers the near side. Troops take the free points around it (Console may show REASSIGNED). No troop stays stuck, and points= never shows a stuck R.");
        AddEnemy(st, "S3E_Enemy", -60f, -2f, _dummy, 4);
        Wall(st, "S3E_Blocker", -60f, -3.5f, 3.5f, 1f);

        Lane(st, 90f, "S3-F  TROOP CAPACITY",
            "Press G for the debug labels. Press 3 (Melee) and TAP once: one troop goes out.\nEXPECT: three enemies are nearby but only ONE attacks it (label ATTACKED 1/1). The other two wait. Now press 2 (Ranged) and tap once: up to TWO enemies attack it (ATTACKED 2/2).\nLimits: Melee 1, Ranged 2, Medic 2, Builder 3.");
        foreach (GameObject cap in new[]
        {
            AddEnemy(st, "S3F_EnemyA", 86f, 4f, _weak, 3),
            AddEnemy(st, "S3F_EnemyB", 90f, 8f, _weak, 3),
            AddEnemy(st, "S3F_EnemyC", 94f, 4f, _weak, 3)
        })
            if (cap != null) Set<EnemyBase>(cap, "ignorePlayer", true);

        EnemyData slammer = MakeEnemyData("EnemyData_Slammer", 400f, 15f, 10f, 1f, 1.5f, 3.5f);
        slammer.heavyAttack = true;
        slammer.heavyInterrupt = 0.8f;
        slammer.heavyKnockback = 2f;
        EditorUtility.SetDirty(slammer);

        Lane(st, -90f, "S3-G  LIGHT vs HEAVY",
            "Press G for labels. Stand next to the left enemy (the hunter) and press I (light hit): nothing happens. Press J (heavy hit): its label shows INTERRUPTED for 1.5 seconds and it freezes.\nEXPECT: ranged troops (press 2) hit it with light attacks and never interrupt it. The right enemy (the slammer) hits troops with HEAVY attacks: a troop is knocked back and stunned (gray ball), not just damaged. Melee troops attached to a target deal attachment damage every second, which never interrupts.");
        GameObject lightTarget = AddEnemy(st, "S3G_Hunter", -94f, 6f, _hunter, 3);
        GameObject heavyHitter = AddEnemy(st, "S3G_Slammer", -86f, 6f, slammer, 3);
        foreach (GameObject g3 in new[] { lightTarget, heavyHitter })
            if (g3 != null) Set<EnemyBase>(g3, "ignorePlayer", true);

        LaneAt(st, -45f, 0f, "S3-H  OVERTHROW HOOK",
            "Press G: the panel shows ATTACHMENT EVENTS and an Overthrow line. Press 3, press Z on the tank, and hold-send 5 troops.\nEXPECT: four ATTACHED lines (4/4), one FIRST ATTACKER line, and Overthrow ELIGIBLE. The fifth troop is a light attacker and gets no ATTACHED line. Press N: STUNNED, Overthrow BLOCKED, the troops stay attached. When the stun ends: STUN ENDED, and the shake-off restarts. Tap right-click: DETACHED (Disengaged). When the shake-off throws them: DETACHED (Thrown), then NO ATTACKERS left.\nThis is the hook that Phase 2 Overthrow will use.");
        GameObject hookTank = AddEnemy(st, "S3H_Tank", -45f, -2f, _tank, 4);
        if (hookTank != null) Set<EnemyBase>(hookTank, "ignorePlayer", true);
    }

    private static void BuildS4()
    {
        Transform st = Station("S4_Carry", -Gap, 0f, "S4  CARRY + WAYPOINTS",
            "Movable objects, waypoints, capture and redirect.");

        Lane(st, -45f, "S4-A  CARRY + SPEED",
            "TAP left-click 3 times (one troop each). The label counts down 3, 2, 1, 0 as troops arrive and turns blue at 0: the object then moves to the waypoint. Send more troops (max 6): the label goes -1, -2, -3 and it moves faster.\nEXPECT: delivered inside the ring (the waypoint's capture zone), the label shows Placed, troops return. A cyan disc shows under the object while it is Active inside the ring.");
        Movable(st, "S4A_Movable", -45f, -5f);
        WP(st, "S4A_Waypoint", -45f, 25f, 0);

        Lane(st, -15f, "S4-B  STEER AROUND DANGER",
            "HOLD left-click so troops pick up the object. While it carries, press Z to target it: it FREEZES in place. Then SWEEP (LEFT + RIGHT mouse) to steer it around the three enemies. Press X to release it.\nEXPECT: the object stops when targeted and follows your cursor while you sweep. After X, it resumes toward the waypoint.");
        Movable(st, "S4B_Movable", -15f, -5f);
        WP(st, "S4B_Waypoint", -15f, 30f, 0);
        AddEnemy(st, "S4B_EnemyL", -19f, 14f, _dummy);
        AddEnemy(st, "S4B_EnemyM", -15f, 15f, _dummy);
        AddEnemy(st, "S4B_EnemyR", -11f, 14f, _dummy);

        Lane(st, 15f, "S4-C  WAYPOINT LOST",
            "HOLD left-click and wait until the object is carried. Press K: the left waypoint flips to the enemy. Press L for the right one. Press K / L again to restore.\nEXPECT: K redirects the object to the other waypoint. K and L together make it STOP. Restore one and it continues.");
        Movable(st, "S4C_Movable", 15f, -5f);
        Waypoint w1 = WP(st, "S4C_WaypointLeft", 5f, 25f, 0);
        Waypoint w2 = WP(st, "S4C_WaypointRight", 25f, 25f, 0);
        GameObject keys = new GameObject("S4C_Keys");
        keys.transform.SetParent(st, false);
        AddKey(keys.transform, KeyCode.K, null, new[] { w1 });
        AddKey(keys.transform, KeyCode.L, null, new[] { w2 });

        Lane(st, 45f, "S4-D  CAPTURE",
            "Walk into the red ring ahead, press ` (All) then Q to place a guard flag inside it with your troops.\nEXPECT: the ring turns blue after a few seconds (more troops = faster). The far blue ring has an enemy inside: it slowly turns RED.");
        WP(st, "S4D_WaypointEnemyOwned", 45f, 0f, 1);
        WP(st, "S4D_WaypointPlayerOwned", 45f, 30f, 0);
        AddEnemy(st, "S4D_Capturer", 45f, 30f, _dummy);

        Lane(st, 70f, "S4-E  GOLD MINE CARRY",
            "TAP left-click 2-3 times.\nEXPECT: troops attach to the mine, then each carries a load slowly to the nearest waypoint ring, deposits it and returns to you on its own (no manual recall needed).");
        Clone("GoldMine", st, 70f, -4f, "S4E_GoldMine");
        WP(st, "S4E_Waypoint", 70f, 25f, 0);
    }

    private static void BuildS5()
    {
        Transform st = Station("S5_Breakables", Gap, 0f, "S5  BREAKABLES",
            "Small, large and indestructible objects, and a wheel.");

        Lane(st, -45f, "S5-A  SMALL BARREL",
            "Press ` (All) and HOLD left-click.\nEXPECT: ALL troops attack from every side, in rings. No slot number. It breaks fast.");
        Breakable(st, "S5A_Barrel", -45f, -4f, false, 200f);

        Lane(st, -15f, "S5-B  LARGE FENCE",
            "Press ` (All) and HOLD left-click.\nEXPECT: only 5 troops attach (the number counts down). It has 250 health and takes longer.");
        Breakable(st, "S5B_Fence", -15f, -4f, true, 250f, 5, false, "TestObject_Fence");

        Lane(st, 15f, "S5-C  INDESTRUCTIBLE",
            "Press Z to target the barricade, then TAP left-click.\nEXPECT: troops arrive, pause, and return. No damage. A plain dispatch ignores it.");
        Breakable(st, "S5C_Barricade", 15f, -4f, true, 250f, 5, true, "TestObject_Barricade");

        Lane(st, 45f, "S5-D  WHEEL + DOOR",
            "TAP left-click twice (2 troops): they cluster and nothing happens. TAP a third time.\nEXPECT: at 3 troops the wheel operates for 3 seconds and the door opens. The troops then return.");
        GameObject wheel = Clone("Interactable", st, 45f, -4f, "S5D_Wheel");
        if (wheel != null)
        {
            Set<AttachableTarget>(wheel, "category", (int)InteractionCategory.Interactable);
            Set<AttachableTarget>(wheel, "requiredUnitsToMove", 3);
            Set<AttachableTarget>(wheel, "maxAttachSlots", 5);
            Set<InteractableObject>(wheel, "operateDuration", 3f);
            Set<InteractableObject>(wheel, "singleUse", true);
        }
        GameObject door = Prim(PrimitiveType.Cube, "S5D_Door", st, new Vector3(45f, _groundY + 1.5f, 14f), new Vector3(8f, 3f, 0.5f), Mat("Door", new Color(0.5f, 0.3f, 0.1f)), true);
        NavMeshObstacle ob = door.AddComponent<NavMeshObstacle>();
        ob.shape = NavMeshObstacleShape.Box;
        ob.carving = true;
        ob.size = Vector3.one;
        if (wheel != null)
        {
            GameObject link = new GameObject("S5D_DoorLink");
            link.transform.SetParent(st, false);
            DoorLink dl = link.AddComponent<DoorLink>();
            dl.wheel = wheel.GetComponent<AttachableTarget>();
            dl.door = door;
            EditorUtility.SetDirty(dl);
        }

        Lane(st, 75f, "S5-E  CRITTERS",
            "Press G for labels. Three small creatures wander ahead. They are harmless.\nEXPECT: each has ONE attach point (the number shows 1). Press Z until one is outlined, press 3 (Melee) and TAP twice: the first troop attaches (number 0, label ATTACHED 1/1), the second is a light attacker at half damage (LIGHT 1). The two small critters die in 3 hits (30 health). The third has 150 health, raised for this test only so you have time to watch.");
        AddCritter(st, "S5E_CritterA", 70f, 4f, _critter);
        AddCritter(st, "S5E_CritterB", 76f, 8f, _critter);
        AddCritter(st, "S5E_CritterTest", 82f, 4f, _critterTest);

        LaneAt(st, 0f, 45f, "S5-F  FEAR (FOUNDATION)",
            "Press G for labels. Press V: the bottom-left tag shows RANGED HITS CAUSE FEAR. Press 2 (Ranged), press Z to target the hunter and hold left-click.\nEXPECT: after 5 ranged hits in 6 seconds the hunter's label shows FEARED and it runs away for 4 seconds, then returns. Press V again and nothing happens: ranged hits are plain Light attacks. This is only the foundation: the full Fear specialisation is Phase 3.");
        GameObject fearHunter = AddEnemy(st, "S5F_Hunter", 0f, 38f, _hunter, 4);
        if (fearHunter != null)
        {
            Set<EnemyBase>(fearHunter, "ignorePlayer", true);
            Set<EnemyBase>(fearHunter, "fearHitsToFlee", 5);
        }
    }

    private static void BuildS6()
    {
        Transform st = Station("S6_Pickups", -Gap, -Gap, "S6  PICKUPS",
            "Gold, potions, gear and a retrievable object.");

        Lane(st, -45f, "S6-A  GOLD + POTION",
            "TAP left-click twice.\nEXPECT: each troop grabs an item and carries it back to you. A popup like +10 Gold appears over your head when it arrives.");
        PickupItemAt(st, "TestGold", "S6A_Gold", -49f, -3f, 0);
        PickupItemAt(st, "TestPotion", "S6A_Potion", -41f, -3f, 0);

        Lane(st, -15f, "S6-B  GEAR",
            "Press 3 (Melee), TAP left-click: that troop pauses a moment to show the item, then equips it (cyan cube above its head). Any troop type can equip gear, up to 4 pieces.\nEXPECT: an 'Army strength' popup appears. Gear does not change damage yet.");
        PickupItemAt(st, "TestGear", "S6B_Gear", -15f, -3f, 1);
        PickupItemAt(st, "TestGear", "S6B_Gear2", -11f, -3f, 1);
        PickupItemAt(st, "TestGear", "S6B_Gear3", -19f, -3f, 1);
        AddEnemy(st, "S6B_Dummy", -15f, 14f, _dummy);

        Lane(st, 15f, "S6-C  RETRIEVABLE",
            "TAP left-click once, then more if needed (1 troop is enough). Press Z to target it and SWEEP to steer.\nEXPECT: the label turns blue and it is carried along a path to the green disc. At the disc it shows Placed.");
        GameObject ret = Clone("Retrievable", st, 15f, -4f, "S6C_Retrievable");
        GameObject dest = new GameObject("S6C_Destination");
        dest.transform.SetParent(st, false);
        dest.transform.localPosition = new Vector3(15f, _groundY, 22f);
        GameObject marker = Disc(dest.transform, "Marker", 0f, 0f, 3f, new Color(0.2f, 1f, 0.4f));
        marker.transform.localPosition = new Vector3(0f, 0.05f, 0f);
        marker.SetActive(false);
        if (ret != null)
        {
            Set<AttachableTarget>(ret, "category", (int)InteractionCategory.Retrievable);
            Set<AttachableTarget>(ret, "requiredUnitsToMove", 1);
            Set<AttachableTarget>(ret, "maxAttachSlots", 3);
            Set<MovableObject>(ret, "fixedDestination", dest.transform);
            Set<MovableObject>(ret, "destinationMarker", marker);
        }

        Lane(st, 45f, "S6-D  STACKING POPUPS",
            "Press ` (All) and HOLD left-click.\nEXPECT: three troops each carry one item. The three popups stack above your head instead of overlapping.");
        PickupItemAt(st, "TestGold", "S6D_GoldA", 41f, -3f, 0);
        PickupItemAt(st, "TestPotion", "S6D_Potion", 45f, -3f, 0);
        PickupItemAt(st, "TestGold", "S6D_GoldB", 49f, -3f, 0);

        Lane(st, 70f, "S6-E  CARRIER KILLED",
            "TAP left-click once. The troop grabs the gold and pauses briefly to show it (yellow ball). During that pause press M: a killer enemy appears right next to it.\nEXPECT: the troop dies ('Lost!'), the gold DROPS where it fell and can be collected again. Press M to remove the enemy.");
        PickupItemAt(st, "TestGold", "S6E_Gold", 70f, 12f, 0);
        GameObject killer = AddEnemy(st, "S6E_Killer", 70f, 8f, _killer);
        if (killer != null)
        {
            killer.SetActive(false);
            GameObject kKeys = new GameObject("S6E_Keys");
            kKeys.transform.SetParent(st, false);
            AddKey(kKeys.transform, KeyCode.M, new[] { killer }, null);
        }
    }

    private static void BuildS7()
    {
        Transform st = Station("S7_Failures", 0f, -Gap, "S7  FAILURE + INTERRUPTION",
            "Troops should never get stuck. Press F12 to reset after each test.");

        Lane(st, -45f, "S7-A  TARGET BREAKS",
            "Press ` (All) and HOLD left-click.\nEXPECT: the first crate breaks fast. Troops pause, go to the second crate, then return to you when it breaks too.");
        Breakable(st, "S7A_CrateWeak", -45f, -5f, false, 60f);
        Breakable(st, "S7A_CrateStrong", -45f, 5f, false, 400f);

        Lane(st, -15f, "S7-B  EMPTY AREA",
            "HOLD left-click (nothing is nearby).\nEXPECT: troops spread out over the blue disc, pause, then return to you.");
        Disc(st, "S7B_Area", -15f, 10f, 6f, new Color(0.3f, 0.6f, 1f));

        Lane(st, 15f, "S7-C  UNREACHABLE",
            "Press Z to target the crate inside the pen, TAP left-click.\nEXPECT: troops stop at the wall, pause, and return. A plain dispatch ignores the crate.");
        Wall(st, "S7C_WallN", 15f, 14f, 9f, 1f);
        Wall(st, "S7C_WallS", 15f, 6f, 9f, 1f);
        Wall(st, "S7C_WallE", 19f, 10f, 1f, 9f);
        Wall(st, "S7C_WallW", 11f, 10f, 1f, 9f);
        Breakable(st, "S7C_Crate", 15f, 10f, false, 200f);

        Lane(st, 45f, "S7-D  COMMITTED TROOPS",
            "HOLD left-click so troops attach to the chest. Then press E to wake the enemy next to it.\nEXPECT: troops stay on the chest and keep attacking. They are not pulled away by the new enemy.");
        Breakable(st, "S7D_Chest", 45f, -3f, true, 800f, 3);
        GameObject enemy = AddEnemy(st, "S7D_Enemy", 50f, 0f, _weak);
        if (enemy != null)
        {
            enemy.SetActive(false);
            GameObject keys = new GameObject("S7D_Keys");
            keys.transform.SetParent(st, false);
            AddKey(keys.transform, KeyCode.E, new[] { enemy }, null);
        }

        Lane(st, 70f, "S7-E  CARRY BLOCKED",
            "HOLD left-click so 3+ troops grab the object. Its waypoint is walled in.\nEXPECT: the object does NOT move (Blocked) and the troops wait on it. Press B to open the walls: it starts moving. Press B again to close them.");
        Movable(st, "S7E_Movable", 70f, -5f);
        WP(st, "S7E_Waypoint", 70f, 28f, 0);
        GameObject pen = new GameObject("S7E_Pen");
        pen.transform.SetParent(st, false);
        Wall(pen.transform, "S7E_WallN", 70f, 32f, 9f, 1f);
        Wall(pen.transform, "S7E_WallS", 70f, 24f, 9f, 1f);
        Wall(pen.transform, "S7E_WallE", 74f, 28f, 1f, 9f);
        Wall(pen.transform, "S7E_WallW", 66f, 28f, 1f, 9f);
        GameObject pKeys = new GameObject("S7E_Keys");
        pKeys.transform.SetParent(st, false);
        AddKey(pKeys.transform, KeyCode.B, new[] { pen }, null);
    }

    private static void BuildS8()
    {
        Transform st = Station("S8_Combat", Gap, -Gap, "S8  ENEMY COMBAT",
            "Backstab, stun, shake-off and enemy target priority. Press 3 (Melee), press Z to target the enemy, then HOLD left-click.");

        Lane(st, -45f, "S8-A  SHAKE-OFF",
            "Press 3 (Melee), press Z, HOLD left-click. Wait.\nEXPECT: about 5 seconds after the first troop attaches, the enemy glows yellow for 1.5 seconds, then throws every attached troop away. Thrown troops take damage, slide back and show a gray ball (stunned). Run it again and RECALL (tap right-click) during the glow: that troop is safe.");
        AddEnemy(st, "S8A_Tank", -45f, -2f, _tank, 4);

        Lane(st, -27f, "S8-B  BACKSTAB",
            "Press 3 (Melee), press Z, HOLD left-click. Troops arrive from behind the enemy.\nEXPECT: the damage numbers on troops behind it show 30 (3x backstab).");
        AddEnemy(st, "S8B_Tank", -27f, -2f, _tank, 4);

        Lane(st, -9f, "S8-C  FRONT (NO BACKSTAB)",
            "Same as S8-B, but this enemy faces YOU.\nEXPECT: damage numbers show 10 (ring) or 5 (front attackers), no 30s. This proves backstab only works from behind.");
        GameObject facing = AddEnemy(st, "S8C_Tank", -9f, -2f, _tank, 4);
        if (facing != null) facing.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

        Lane(st, 9f, "S8-D  STUN",
            "Press 3 (Melee), press Z, HOLD left-click. Once troops are hitting it, press N (test key only).\nEXPECT: for 5 seconds the enemy cannot move or attack and a pending shake-off is cancelled. Damage numbers do NOT change.");
        AddEnemy(st, "S8D_Tank", 9f, -2f, _tank, 4);

        Lane(st, 27f, "S8-F  CART FIRST",
            "Walk to the cart. Press Z until the cart has an outline, then TAP left-click twice: two troops cluster around it (they do not damage it). Then press E to wake the hunter.\nEXPECT: the hunter ignores your closer troops and walks to the CART and attacks it. The Console shows 'target -> S8F_Cart'. When the cart breaks, it turns on your troops. Press X to clear your target afterwards. With 3 troops the cart is carried instead.");
        GameObject cart = Movable(st, "S8F_Cart", 27f, -4f);
        if (cart != null)
        {
            Set<MovableObject>(cart, "isCart", true);
            Set<MovableObject>(cart, "cartHealth", 100f);
        }
        GameObject hunter = AddEnemy(st, "S8F_Hunter", 27f, 4f, _hunter, 4);
        if (hunter != null)
        {
            Set<EnemyBase>(hunter, "ignorePlayer", true);
            hunter.SetActive(false);
            GameObject hk = new GameObject("S8F_Keys");
            hk.transform.SetParent(st, false);
            AddKey(hk.transform, KeyCode.E, new[] { hunter }, null);
        }

        Lane(st, 45f, "S8-G  NEAREST FIRST",
            "Press 3 (Melee), TAP left-click twice (two troops).\nEXPECT: the hunter goes for the NEAREST troop. If two troops are about equally close, it prefers the one that hit it last.");
        hunter = AddEnemy(st, "S8G_Hunter", 45f, -2f, _hunter, 4);
        if (hunter != null) Set<EnemyBase>(hunter, "ignorePlayer", true);

        Lane(st, 63f, "S8-H  MINIBOSS (5 POINTS)",
            "Press 3 (Melee), press Z, HOLD left-click.\nEXPECT: it is clearly bigger than you. The number shows 5 and 5 troops fit around it without overlapping. It has 1500 HP (see the HEALTH box). It hits hard, so expect losses.");
        AddMiniboss(st, "S8H_Miniboss", 63f, -2f, _mini);

        Lane(st, 81f, "S8-I  BOSS (6 POINTS)",
            "Press 3 (Melee), press Z, HOLD left-click.\nEXPECT: it is the biggest enemy. The number shows 6 and 6 troops fit around it. It has 3000 HP.");
        AddBoss(st, "S8I_Boss", 81f, -2f, _boss);

        Lane(st, 99f, "S8-J  COMBINED TEST",
            "1 Press Z, press 3, TAP once: COUNTERED.\n" +
            "2 HOLD left-click: OVERWHELMED, 4 ring + 1 front troop.\n" +
            "3 Press N: STUNNED, shake-off PAUSED, troops stay attached.\n" +
            "4 TAP right-click: freed point gets reused.\n" +
            "5 After the stun ends: it glows, then throws.\n" +
            "6 F12, walk behind it, tap: BYPASS BACK.\n" +
            "7 Press Y: 6 enemies, [OOOO], no camera spin.");
        GameObject combo = AddEnemy(st, "S8J_Hunter", 99f, -2f, _hunter, 4);
        if (combo != null) Set<EnemyBase>(combo, "ignorePlayer", true);
        if (combo != null) combo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

        Sign(st, "MORE TESTS NORTH:  S8-K ROAR (LEFT)   S8-M CONCEAL (MIDDLE)   S8-L SIZE LINEUP (RIGHT)", 0f, 12f, 3.5f);

        LaneAt(st, -30f, 45f, "S8-K  TURRET ROAR",
            "1 Press ` (all troops), then press Q: every troop runs to a guard flag. With 4 or fewer troops left with you, you are in TURRET MODE: you cannot walk, only turn.\n2 Press Y: six enemies surround you and attach (G panel: [OOOO]).\n3 Press R: a ring expands, the enemies are pushed back and staggered, and your attach points empty. They walk back and re-attach.\nEXPECT: R has a 12-second cooldown and only works in Turret Mode.");
        AddEnemy(st, "S8K_RoarTarget", -30f, 36f, _dummy, 3);

        EnemyData lineMini = MakeEnemyData("EnemyData_LineupMini", 1500f, 0f, 0.5f, 0f, 1.5f, 1f);
        EnemyData lineBoss = MakeEnemyData("EnemyData_LineupBoss", 3000f, 0f, 0.5f, 0f, 1.5f, 1f);
        lineMini.passive = true;
        lineBoss.passive = true;
        lineMini.category = EnemyCategory.Miniboss;
        lineBoss.category = EnemyCategory.Boss;
        EditorUtility.SetDirty(lineMini);
        EditorUtility.SetDirty(lineBoss);

        LaneAt(st, 30f, 45f, "S8-L  SIZE LINEUP",
            "Walk north (+Z) about 20 units: four enemies stand in a row, smallest to largest. They are passive, so you can look closely.\nEXPECT: size, health and attach points grow together. Press Z on each one: the counter shows 3, 4, 5, 6. Press G to see their health (600, 600, 1500, 3000). The miniboss is clearly bigger than you, and the boss is bigger again.\nTo see the attack wind-up (enemy grows, tints orange, red disc on the ground), fight the miniboss at S8-H or the boss at S8-I.");
        AddEnemy(st, "S8L_Standard3", 12f, 53f, _dummy, 3);
        AddEnemy(st, "S8L_Standard4", 21f, 53f, _dummy, 4);
        AddMiniboss(st, "S8L_Miniboss", 33f, 53f, lineMini);
        AddBoss(st, "S8L_Boss", 52f, 53f, lineBoss);

        LaneAt(st, 0f, 45f, "S8-M  STEALTH / CAMOUFLAGE",
            "Press G for labels. Press 3 (Melee), press Z to target the hunter, and TAP once: it is aware and faces you, so the troop is COUNTERED.\nNow press C: the Melee troops get a cyan ball above them (concealed). TAP again.\nEXPECT: BYPASS: CONCEALED, and the troop attaches. Press C again to reveal and the counter returns. Ranged and other troop types are not concealed by C.");
        GameObject concealHunter = AddEnemy(st, "S8M_Hunter", 0f, 38f, _hunter, 4);
        if (concealHunter != null)
        {
            Set<EnemyBase>(concealHunter, "ignorePlayer", true);
            concealHunter.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        }
    }

    private static void BuildS9()
    {
        Transform st = Station("S9_OverthrowCharge", 0f, 55f, "S9  OVERTHROW + BUILDER CHARGE",
            "Big open arena. Row 1: Overthrow tests. Row 2: Player and troop Overthrow, Builder charge. Press 1 (Builder) for charge tests, T = charge. Press G for the debug panel.");
        Prim(PrimitiveType.Cube, "S9_Floor", st, new Vector3(0f, _groundY + 0.015f, 17.5f), new Vector3(200f, 0.02f, 100f), Mat("S9Floor", new Color(0.16f, 0.18f, 0.24f)), false);

        // ---------------- row 1: Overthrow ----------------
        Lane(st, -75f, "S9-A  COUNTDOWN + WARNING",
            "Press 3 (Melee), press Z, HOLD left-click.\nEXPECT: the log shows OVERTHROW start and the panel counts up to 6.5. Nothing shows before 5.0s. At 5.0s the OVERTHROW indicator appears over the tank and it pulses yellow. At 6.5s every attached troop is thrown ONCE (gray ball).");
        AddEnemy(st, "S9A_Tank", -75f, -2f, _tank, 4);

        Lane(st, -45f, "S9-B  MORE ATTACKERS = MORE DAMAGE",
            "Press 3, press Z, TAP left-click once, then TAP again every second or two.\nEXPECT: the panel shows +dmg/tick growing with every attacker (asset defaults: +0, +3, +6, +9). Extra damage numbers tick over the tank. The countdown never restarts and never extends.");
        AddEnemy(st, "S9B_Tank", -45f, -2f, _tank, 4);

        Lane(st, -15f, "S9-C  RECALL",
            "Press 3, press Z, HOLD left-click, then TAP right-click once.\nEXPECT: one attached troop leaves, the rest stay, the timer keeps running, and only the remaining troops are thrown. Run it again and HOLD right-click before the end: Overthrow cancelled, indicator gone, nobody thrown.");
        AddEnemy(st, "S9C_Tank", -15f, -2f, _tank, 4);

        Lane(st, 15f, "S9-D  STUN PAUSES THE TIMER",
            "Press 3, press Z, HOLD left-click, then press N (test key).\nEXPECT: the panel shows PAUSED (stunned), the indicator turns gray, and the timer resumes from the same time after 5 seconds. Press N BEFORE sending troops: the countdown only starts after the stun ends.");
        AddEnemy(st, "S9D_Tank", 15f, -2f, _tank, 4);

        Lane(st, 45f, "S9-E  ENEMY AI REACTION",
            "Press G, press 3, press Z, HOLD left-click.\nEXPECT: about 2 seconds after the countdown starts the hunter REACTS (log line and REACTING label), turns on the attached troops, and the Overthrow finishes faster (about 5s). Recall everyone: the reaction stops.");
        GameObject reactor = AddEnemy(st, "S9E_Hunter", 45f, -2f, _hunter, 4);
        if (reactor != null) Set<EnemyBase>(reactor, "ignorePlayer", true);

        Lane(st, 75f, "S9-F  CANNOT BE OVERTHROWN",
            "Press 3, press Z, HOLD left-click.\nEXPECT: troops attach (the number counts down) but there is no countdown, no warning and no throw. In Play mode tick CAN BE OVERTHROWN on S9F_Tank and the countdown starts.");
        GameObject immune = AddEnemy(st, "S9F_Tank", 75f, -2f, _tank, 4);
        if (immune != null) Set<EnemyBase>(immune, "canBeOverthrown", false);

        // ---------------- row 2: Player, troops, Builder charge ----------------
        LaneAt(st, -90f, 45f, "S9-G  PLAYER OVERTHROW",
            "Press G, then press Y: six enemies surround you.\nEXPECT: Attach [OOOO], the panel shows Overthrow: running, the indicator appears over you at 5s, and at 6.5s the attached enemies are pushed back and stunned. You take no damage from the throw itself. Press Y again to remove them.");

        LaneAt(st, -60f, 45f, "S9-H  TROOP OVERTHROWN BY ENEMIES",
            "Press G, press 3 (Melee), TAP left-click once.\nEXPECT: ONE enemy attaches (ATTACKED 1/1, then OT running), the other two wait. At 6.5s it is pushed back and stunned, then comes back. Try 2 (Ranged) and tap once: two enemies attach.");
        foreach (GameObject g in new[]
        {
            AddEnemy(st, "S9H_EnemyA", -66f, 43f, _weak, 3),
            AddEnemy(st, "S9H_EnemyB", -60f, 47f, _weak, 3),
            AddEnemy(st, "S9H_EnemyC", -54f, 43f, _weak, 3)
        })
        {
            if (g == null) continue;
            Set<EnemyBase>(g, "ignorePlayer", true);
            Set<EnemyBase>(g, "attachToTroops", true);
        }

        LaneAt(st, -30f, 45f, "S9-I  CHARGE INTO A GROUP",
            "Press 1 (Builder), HOLD left-click so the Builders go out, then press T.\nEXPECT: the Builders run forward fast. Every enemy they touch is knocked back and stunned, once per charge (Console: CHARGE hit). The charge ends after about 18 units and they return. Pressing T again within 4 seconds does nothing.");
        for (int i = 0; i < 5; i++)
            AddEnemy(st, "S9I_Dummy" + i, -30f + (i - 2) * 3.5f, 41f + (i % 2) * 3f, _dummy, 3);

        EnemyData slammer = MakeEnemyData("EnemyData_ChargeSlammer", 400f, 15f, 10f, 1f, 1.5f, 3.5f);
        slammer.heavyAttack = true;
        slammer.heavyInterrupt = 0.8f;
        slammer.heavyKnockback = 2f;
        EditorUtility.SetDirty(slammer);
        LaneAt(st, 0f, 45f, "S9-J  FRONTAL PROTECTION",
            "Press 1, HOLD left-click, then press T toward the slammer.\nEXPECT: while charging, its heavy hits do NOT knock the Builder back or stun it, but the Builder still loses health. A Builder standing still next to it IS knocked back and stunned. Charge protection ends with the charge.");
        GameObject slam = AddEnemy(st, "S9J_Slammer", 0f, 43f, slammer, 3);
        if (slam != null) Set<EnemyBase>(slam, "ignorePlayer", true);

        LaneAt(st, 30f, 45f, "S9-K  SIDE / REAR INTERRUPT",
            "Press 1, HOLD left-click, press O (wakes the hunter beside the lane), then press T.\nEXPECT: the hunter hits the charging Builders from the side or rear and the charge ends (Console: interrupted from side/rear). A frontal hit never ends it. Press O again to remove the hunter.");
        GameObject sideHunter = AddEnemy(st, "S9K_Hunter", 39f, 40f, _hunter, 4);
        if (sideHunter != null)
        {
            Set<EnemyBase>(sideHunter, "ignorePlayer", true);
            sideHunter.SetActive(false);
            GameObject ok = new GameObject("S9K_Keys");
            ok.transform.SetParent(st, false);
            AddKey(ok.transform, KeyCode.O, new[] { sideHunter }, null);
        }

        LaneAt(st, 60f, 45f, "S9-L  ENEMY BUILDER CHARGE",
            "Press 3, TAP left-click once so one troop walks north toward it.\nEXPECT: when the troop is within about 10 units the enemy Builder charges (Console: CHARGE start). The troop is knocked back and stunned and takes no damage. The enemy then has a 4 second cooldown.");
        GameObject eb1 = AddEnemy(st, "S9L_EnemyBuilder", 60f, 43f, _hunter, 4);
        if (eb1 != null)
        {
            Set<EnemyBase>(eb1, "ignorePlayer", true);
            Set<EnemyBase>(eb1, "isBuilder", true);
        }

        LaneAt(st, 90f, 45f, "S9-M  BUILDER VS BUILDER",
            "Press 1, HOLD left-click so your Builders are near it, press Z on it, then press T straight at it.\nEXPECT: when both charge head-on, nobody is hit and neither charge is interrupted. Come at it from the side or from behind and it is stunned and its charge ends.");
        GameObject eb2 = AddEnemy(st, "S9M_EnemyBuilder", 90f, 43f, _hunter, 4);
        if (eb2 != null)
        {
            Set<EnemyBase>(eb2, "ignorePlayer", true);
            Set<EnemyBase>(eb2, "isBuilder", true);
        }
    }

    // ---------------------------------------------------------------- builders

    private static Transform Station(string name, float wx, float wz, string title, string desc)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(_root, false);
        g.transform.position = new Vector3(wx, 0f, wz);
        GameObject sp = new GameObject("Spawn");
        sp.transform.SetParent(g.transform, false);
        sp.transform.localPosition = new Vector3(0f, _playerY, -27f);
        Spawns.Add(sp.transform);
        AddHint(sp.transform, title, desc, 5f);
        Sign(g.transform, title, 0f, -24f, 5.5f);
        return g.transform;
    }

    private static void Lane(Transform st, float x, string title, string body)
    {
        LaneAt(st, x, 0f, title, body);
    }

    private static void LaneAt(Transform st, float x, float zOff, string title, string body)
    {
        Vector3 wp = st.position + new Vector3(x, 0f, -15f + zOff);
        if (_hasGround && (wp.x < _groundBounds.min.x + 12f || wp.x > _groundBounds.max.x - 12f ||
                           wp.z < _groundBounds.min.z + 12f || wp.z > _groundBounds.max.z - 12f))
            Debug.LogWarning("[TestArena] Lane '" + title + "' is near or outside the ground at " + wp);

        GameObject pad = Prim(PrimitiveType.Cylinder, "Pad", st, new Vector3(x, _groundY + 0.03f, -15f + zOff), new Vector3(3f, 0.025f, 3f), Mat("Pad", new Color(0.2f, 0.9f, 0.3f)), false);
        AddHint(pad.transform, title, body, 3f);
        Sign(st, title, x, -18f + zOff, 3.5f);
    }

    private static void AddHint(Transform t, string title, string body, float radius)
    {
        ArenaHintZone z = t.gameObject.AddComponent<ArenaHintZone>();
        z.title = title;
        z.body = body;
        z.radius = radius;
        EditorUtility.SetDirty(z);
    }

    private static void Sign(Transform parent, string text, float x, float z, float y)
    {
        GameObject s = new GameObject("Sign");
        s.transform.SetParent(parent, false);
        s.transform.localPosition = new Vector3(x, y, z);
        Prim(PrimitiveType.Cube, "Board", s.transform, Vector3.zero, new Vector3(10f, 1.8f, 0.2f), Mat("Board", new Color(0.07f, 0.09f, 0.13f)), false);
        GameObject t = new GameObject("Text", typeof(RectTransform), typeof(TextMeshPro));
        t.transform.SetParent(s.transform, false);
        t.transform.localPosition = new Vector3(0f, 0f, -0.15f);
        t.GetComponent<RectTransform>().sizeDelta = new Vector2(9.6f, 1.5f);
        TextMeshPro tmp = t.GetComponent<TextMeshPro>();
        tmp.text = text;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 1f;
        tmp.fontSizeMax = 8f;
        tmp.color = Color.white;
    }

    private static GameObject Breakable(Transform st, string name, float x, float z, bool large, float hp,
        int slots = -1, bool indestructible = false, string template = null)
    {
        string tpl = template ?? (large ? "TestObject_Breakable" : "TestObject_Barrel");
        GameObject go = Clone(tpl, st, x, z, name);
        if (go == null) return null;
        Set<BreakableObject>(go, "size", large ? 1 : 0);
        Set<BreakableObject>(go, "maxHealth", hp);
        Set<BreakableObject>(go, "indestructible", indestructible);
        Set<AttachableTarget>(go, "category", (int)InteractionCategory.Breakable);
        Set<AttachableTarget>(go, "requiredUnitsToMove", 0);
        if (slots > 0) Set<AttachableTarget>(go, "maxAttachSlots", slots);
        return go;
    }

    private static GameObject AddEnemy(Transform st, string name, float x, float z, EnemyData data, int slots = 3)
    {
        GameObject e = Clone("Enemy", st, x, z, name);
        if (e == null) return null;
        Set<EnemyBase>(e, "enemyData", data);
        Set<AttachableTarget>(e, "maxAttachSlots", slots);
        Set<AttachableTarget>(e, "settings", AttachFor(slots));
        Set<AttachableTarget>(e, "requiredUnitsToMove", 0);
        return e;
    }

    // Changes the ring radius but keeps the same absolute ring height the prefab had.
    private static void SetRingKeepHeight(GameObject e, float newRadius)
    {
        AttachableTarget at = e.GetComponent<AttachableTarget>();
        if (at == null) return;
        SerializedObject so = new SerializedObject(at);
        float h0 = so.FindProperty("attachPointHeight").floatValue;
        float r0 = so.FindProperty("attachRadius").floatValue;
        so.FindProperty("attachRadius").floatValue = newRadius;
        so.FindProperty("ringHeightOverride").floatValue = h0 * r0;
        so.ApplyModifiedProperties();
    }

    private static GameObject AddBigEnemy(Transform st, string name, float x, float z, EnemyData data, int slots, float scale, float ring, float front, float uiHeight)
    {
        GameObject e = AddEnemy(st, name, x, z, data, slots);
        if (e == null) return null;
        e.transform.localScale = Vector3.one * scale;
        SetRingKeepHeight(e, ring);
        Set<AttachableTarget>(e, "frontRadius", front);
        Set<AttachableTarget>(e, "uiOffset", new Vector3(0f, uiHeight, 0f));
        Set<AttachableTarget>(e, "maxFrontAttackers", slots >= 6 ? 4 : 3);
        Set<EnemyBase>(e, "knockbackMultiplier", scale >= 4.5f ? 0.25f : 0.5f);
        return e;
    }

    private static GameObject AddMiniboss(Transform st, string name, float x, float z, EnemyData data)
    {
        return AddBigEnemy(st, name, x, z, data, 5, 3.5f, 3.9f, 5.4f, 7f);
    }

    private static GameObject AddBoss(Transform st, string name, float x, float z, EnemyData data)
    {
        return AddBigEnemy(st, name, x, z, data, 6, 5.2f, 5.4f, 7.2f, 9f);
    }

    private static GameObject AddCritter(Transform st, string name, float x, float z, EnemyData data)
    {
        GameObject e = AddEnemy(st, name, x, z, data, 1);
        if (e == null) return null;
        e.transform.localScale = Vector3.one * 0.5f;
        Set<AttachableTarget>(e, "settings", _attachCritter);
        SetRingKeepHeight(e, 1.0f);
        Set<AttachableTarget>(e, "frontRadius", 1.8f);
        Set<AttachableTarget>(e, "uiOffset", new Vector3(0f, 1.6f, 0f));
        Set<AttachableTarget>(e, "maxFrontAttackers", 3);
        Set<EnemyBase>(e, "canShakeOff", false);
        Set<EnemyBase>(e, "ignorePlayer", true);
        return e;
    }

    private static GameObject Movable(Transform st, string name, float x, float z)
    {
        GameObject go = Clone("Movable", st, x, z, name);
        if (go == null) return null;
        Set<AttachableTarget>(go, "category", (int)InteractionCategory.Movable);
        Set<AttachableTarget>(go, "requiredUnitsToMove", 3);
        Set<AttachableTarget>(go, "maxAttachSlots", 6);
        Set<AttachableTarget>(go, "minMoveSpeed", 2f);
        Set<AttachableTarget>(go, "maxMoveSpeed", 5f);
        Set<MovableObject>(go, "fixedDestination", null);
        GameObject ring = Prim(PrimitiveType.Cylinder, "ActiveRing", go.transform, new Vector3(0f, -0.48f, 0f),
            new Vector3(3f, 0.01f, 3f), Mat("Active", new Color(0.2f, 0.9f, 1f)), false);
        ring.SetActive(false);
        Set<MovableObject>(go, "activeVisual", ring);
        return go;
    }

    private static Waypoint WP(Transform st, string name, float x, float z, int owner)
    {
        GameObject go = Clone("Waypoint", st, x, z, name);
        if (go == null) return null;
        Set<Waypoint>(go, "owner", owner);
        Set<Waypoint>(go, "debugFakePlayerUnits", 0);
        Set<Waypoint>(go, "debugFakeEnemyUnits", 0);
        Set<Waypoint>(go, "zoneRadius", 4f);
        return go.GetComponent<Waypoint>();
    }

    private static void PickupItemAt(Transform st, string template, string name, float x, float z, int mode)
    {
        GameObject go = Clone(template, st, x, z, name);
        if (go == null) return;
        Set<PickupItem>(go, "mode", mode);
    }

    private static void AddKey(Transform parent, KeyCode key, GameObject[] toggles, Waypoint[] flips)
    {
        GameObject g = new GameObject("Key_" + key);
        g.transform.SetParent(parent, false);
        KeyEventTrigger k = g.AddComponent<KeyEventTrigger>();
        k.key = key;
        k.toggleObjects = toggles ?? new GameObject[0];
        k.flipWaypoints = flips ?? new Waypoint[0];
        EditorUtility.SetDirty(k);
    }

    private static GameObject Wall(Transform st, string name, float x, float z, float sx, float sz)
    {
        GameObject g = Prim(PrimitiveType.Cube, name, st, new Vector3(x, _groundY + 1f, z), new Vector3(sx, 2f, sz), Mat("Wall", new Color(0.35f, 0.35f, 0.4f)), true);
        NavMeshObstacle o = g.AddComponent<NavMeshObstacle>();
        o.shape = NavMeshObstacleShape.Box;
        o.carving = true;
        o.center = Vector3.zero;
        o.size = Vector3.one;
        return g;
    }

    private static GameObject Disc(Transform parent, string name, float x, float z, float radius, Color c)
    {
        return Prim(PrimitiveType.Cylinder, name, parent, new Vector3(x, _groundY + 0.03f, z), new Vector3(radius * 2f, 0.02f, radius * 2f), Mat("Disc_" + ColorUtility.ToHtmlStringRGB(c), c), false);
    }

    private static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool collider)
    {
        GameObject g = GameObject.CreatePrimitive(type);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = localPos;
        g.transform.localScale = scale;
        if (mat != null) g.GetComponent<Renderer>().sharedMaterial = mat;
        if (!collider)
        {
            Collider c = g.GetComponent<Collider>();
            if (c != null) UnityEngine.Object.DestroyImmediate(c);
        }
        return g;
    }

    private static GameObject Clone(string template, Transform parent, float x, float z, string newName)
    {
        GameObject t = FindAny(template, true);
        if (t == null) return null;
        GameObject c = UnityEngine.Object.Instantiate(t);
        c.name = newName;
        c.transform.SetParent(parent, false);
        c.transform.localPosition = new Vector3(x, t.transform.position.y, z);
        c.transform.localRotation = Quaternion.identity;
        c.SetActive(true);
        return c;
    }

    // ---------------------------------------------------------------- HUD

    private static void BuildHud(out GameObject helpPanel, out GameObject hintPanel, out TextMeshProUGUI hintLabel)
    {
        GameObject canvasGo = GameObject.Find("Canvas");
        if (canvasGo == null)
        {
            canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        }
        Transform canvas = canvasGo.transform;

        foreach (string n in new[] { "ArenaHelpPanel", "ArenaHintPanel" })
        {
            Transform old = canvas.Find(n);
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
        }

        helpPanel = UiPanel(canvas, "ArenaHelpPanel", new Vector2(1f, 1f), new Vector2(-10f, -10f), new Vector2(560f, 500f));
        TextMeshProUGUI help = UiText(helpPanel.transform, 14f);
        help.text =
            "<size=125%><b><color=#7fd1ff>CONTROLS</color></b></size>\n" +
            "<b><color=#ffd966>MOVE</color></b>\n" +
            "<color=#9ad>WASD</color> move     <color=#9ad>Hold RIGHT mouse + move</color> rotate camera\n" +
            "<color=#9ad>Esc</color> free the mouse cursor\n\n" +
            "<b><color=#ffd966>TROOP GROUP</color></b>\n" +
            "<color=#9ad>`</color> All    <color=#9ad>1</color> Builder    <color=#9ad>2</color> Ranged    <color=#9ad>3</color> Melee    <color=#9ad>4</color> Medic\n\n" +
            "<b><color=#ffd966>COMMANDS</color></b>\n" +
            "<color=#9ad>LEFT click</color> tap = send 1, hold = send group\n" +
            "<color=#9ad>RIGHT click</color> tap = recall 1, hold = recall group\n" +
            "<color=#9ad>LEFT + RIGHT</color> sweep (steer troops directly)\n" +
            "<color=#9ad>Z</color> target nearest / next     <color=#9ad>X</color> clear target\n" +
            "<color=#9ad>Q</color> guard flag\n" +
            "<color=#9ad>Ctrl</color> hold = plan route, release = save, tap = run\n\n" +
            "<b><color=#ffd966>READING THE WORLD</color></b>\n" +
            "Ring number on an enemy = free attach points\n" +
            "Ring number on a movable = troops still needed\n" +
            "Waypoint ring: <color=#6fa8ff>blue</color> yours, <color=#ff6666>red</color> enemy\n\n" +
            "<b><color=#ffd966>TEST KEYS</color></b>\n" +
            "<color=#9ad>G</color> combat debug panel     <color=#9ad>Y</color> 6 enemies attack you\n" +
            "<color=#9ad>N</color> stun enemies     <color=#9ad>U</color> human target aware / unaware\n" +
            "<color=#9ad>E</color> wake enemy     <color=#9ad>M</color> killer     <color=#9ad>B</color> open walls     <color=#9ad>K / L</color> flip waypoint\n\n" +
            "<color=#9ad>F1</color> Hub   <color=#9ad>F2-F9</color> stations   <color=#9ad>H</color> hide this   <color=#9ad>F12</color> reset";

        hintPanel = UiPanel(canvas, "ArenaHintPanel", new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(760f, 260f));
        hintLabel = UiText(hintPanel.transform, 17f);
        hintLabel.text = "";
        hintPanel.SetActive(false);
    }

    private static GameObject UiPanel(Transform canvas, string name, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        GameObject p = new GameObject(name, typeof(RectTransform), typeof(Image));
        p.transform.SetParent(canvas, false);
        RectTransform rt = p.GetComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        p.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.65f);
        p.GetComponent<Image>().raycastTarget = false;
        return p;
    }

    private static TextMeshProUGUI UiText(Transform parent, float size)
    {
        GameObject t = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        t.transform.SetParent(parent, false);
        RectTransform rt = t.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(12f, 12f);
        rt.offsetMax = new Vector2(-12f, -12f);
        TextMeshProUGUI tmp = t.GetComponent<TextMeshProUGUI>();
        tmp.fontSize = size;
        tmp.alignment = TextAlignmentOptions.TopLeft;
        tmp.color = Color.white;
        tmp.raycastTarget = false;
        return tmp;
    }

    // ---------------------------------------------------------------- scene prep

    private static void ArchiveOldContent()
    {
        GameObject oldGo = FindAny("OldPrototype", false);
        if (oldGo == null) oldGo = new GameObject("OldPrototype");
        foreach (string n in OldNames)
        {
            GameObject g = FindAny(n, false);
            if (g != null && g.transform.parent != oldGo.transform) g.transform.SetParent(oldGo.transform, true);
        }
        oldGo.SetActive(false);
    }

    private static void PrepareScene()
    {
        GameObject flora = GameObject.Find("World/Flora");
        if (flora != null) flora.SetActive(false);

        UnitPool pool = UnityEngine.Object.FindObjectOfType<UnitPool>();
        if (pool != null)
        {
            SerializedObject so = new SerializedObject(pool);
            SerializedProperty list = so.FindProperty("prefabConfigs");
            if (list != null)
            {
                for (int i = 0; i < list.arraySize; i++)
                {
                    UnitAgent prefab = list.GetArrayElementAtIndex(i).FindPropertyRelative("prefab").objectReferenceValue as UnitAgent;
                    if (prefab == null) continue;
                    SerializedObject pso = new SerializedObject(prefab);
                    SerializedProperty sr = pso.FindProperty("searchRadius");
                    if (sr != null && !Mathf.Approximately(sr.floatValue, 15f))
                    {
                        sr.floatValue = 15f;
                        pso.ApplyModifiedProperties();
                        EditorUtility.SetDirty(prefab);
                    }
                    SerializedProperty pp = pso.FindProperty("pickupPauseTime");
                    if (pp != null && !Mathf.Approximately(pp.floatValue, 1f))
                    {
                        pp.floatValue = 1f;
                        pso.ApplyModifiedProperties();
                        EditorUtility.SetDirty(prefab);
                    }
                }
                AssetDatabase.SaveAssets();
            }
        }

        SwarmController swarm = UnityEngine.Object.FindObjectOfType<SwarmController>();
        if (swarm != null)
        {
            SerializedObject sso = new SerializedObject(swarm);
            SerializedProperty lp = sso.FindProperty("maxSweepLeashDistance");
            if (lp != null) { lp.floatValue = 25f; sso.ApplyModifiedProperties(); EditorUtility.SetDirty(swarm); }
        }

        AddAlwaysIncludedShader("Sprites/Default");
    }

    private static void AddAlwaysIncludedShader(string shaderName)
    {
        Shader sh = Shader.Find(shaderName);
        if (sh == null) return;
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
        if (assets == null || assets.Length == 0) return;
        SerializedObject so = new SerializedObject(assets[0]);
        SerializedProperty arr = so.FindProperty("m_AlwaysIncludedShaders");
        if (arr == null) return;
        for (int i = 0; i < arr.arraySize; i++)
            if (arr.GetArrayElementAtIndex(i).objectReferenceValue == sh) return;
        arr.arraySize++;
        arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = sh;
        so.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();
    }

    private static void TryBake()
    {
        try
        {
            Type surfType = Type.GetType("Unity.AI.Navigation.NavMeshSurface, Unity.AI.Navigation");
            Component surf = surfType != null ? UnityEngine.Object.FindObjectOfType(surfType) as Component : null;
            if (surf == null) { Debug.LogWarning("[TestArena] NavMesh Surface not found. Bake it manually (World > NavMesh Surface > Bake)."); return; }

            SerializedObject so = new SerializedObject(surf);
            SerializedProperty p = so.FindProperty("m_CollectObjects");
            if (p != null) { p.enumValueIndex = 2; so.ApplyModifiedProperties(); }

            Type mgr = Type.GetType("Unity.AI.Navigation.Editor.NavMeshAssetManager, Unity.AI.Navigation.Editor");
            object inst = mgr != null ? mgr.GetProperty("instance")?.GetValue(null) : null;
            var method = inst != null ? inst.GetType().GetMethod("StartBakingSurfaces") : null;
            if (method != null) method.Invoke(inst, new object[] { new UnityEngine.Object[] { surf } });
            else Debug.LogWarning("[TestArena] Could not start the bake automatically. Click Bake on World > NavMesh Surface once.");
        }
        catch (Exception e)
        {
            Debug.LogWarning("[TestArena] Bake failed: " + e.Message + ". Click Bake on World > NavMesh Surface once.");
        }
    }

    // ---------------------------------------------------------------- helpers

    private static GameObject FindAny(string name, bool warn)
    {
        foreach (Transform t in Resources.FindObjectsOfTypeAll<Transform>())
        {
            GameObject go = t.gameObject;
            if (go.name != name || !go.scene.IsValid() || EditorUtility.IsPersistent(go)) continue;
            if (_root != null && t.IsChildOf(_root)) continue;
            return go;
        }
        if (warn) Debug.LogWarning("[TestArena] Template not found in scene: " + name);
        return null;
    }

    private static void Set<T>(GameObject go, string prop, object value) where T : Component
    {
        if (go == null) return;
        T c = go.GetComponent<T>();
        if (c == null) { Debug.LogWarning("[TestArena] " + go.name + " has no " + typeof(T).Name); return; }
        SerializedObject so = new SerializedObject(c);
        SerializedProperty p = so.FindProperty(prop);
        if (p == null) { Debug.LogWarning("[TestArena] Missing property '" + prop + "' on " + typeof(T).Name); return; }

        if (value == null) p.objectReferenceValue = null;
        else if (value is UnityEngine.Object o) p.objectReferenceValue = o;
        else if (value is bool b) p.boolValue = b;
        else if (value is int i) { if (p.propertyType == SerializedPropertyType.Enum) p.enumValueIndex = i; else p.intValue = i; }
        else if (value is float f) p.floatValue = f;
        else if (value is Vector3 v3) p.vector3Value = v3;
        else if (value is string s) p.stringValue = s;
        so.ApplyModifiedProperties();
    }

    private static AttachmentSettings MakeAttach(string name, int points)
    {
        string path = "Assets/TestArena/Settings/" + name + ".asset";
        AttachmentSettings a = AssetDatabase.LoadAssetAtPath<AttachmentSettings>(path);
        if (a == null)
        {
            a = ScriptableObject.CreateInstance<AttachmentSettings>();
            AssetDatabase.CreateAsset(a, path);
        }
        a.maxAttachmentPoints = points;
        EditorUtility.SetDirty(a);
        return a;
    }

    private static AttachmentSettings AttachFor(int slots)
    {
        AttachmentSettings a;
        return AttachBySlots.TryGetValue(slots, out a) ? a : null;
    }

    private static EnemyData MakeEnemyData(string name, float hp, float dmg, float aggro, float patrol, float interval, float speed)
    {
        string path = "Assets/TestArena/" + name + ".asset";
        EnemyData d = AssetDatabase.LoadAssetAtPath<EnemyData>(path);
        if (d == null)
        {
            d = ScriptableObject.CreateInstance<EnemyData>();
            AssetDatabase.CreateAsset(d, path);
        }
        d.maxHP = hp;
        d.attackDamage = dmg;
        d.aggroRange = aggro;
        d.patrolRadius = patrol;
        d.attackInterval = interval;
        d.moveSpeed = speed;
        d.attackRange = 2f;
        EditorUtility.SetDirty(d);
        return d;
    }

    private static Material Mat(string name, Color c)
    {
        Material m;
        if (Mats.TryGetValue(name, out m) && m != null) return m;
        string path = "Assets/TestArena/Materials/" + name + ".mat";
        m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, path);
        }
        m.color = c;
        EditorUtility.SetDirty(m);
        Mats[name] = m;
        return m;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        string leaf = System.IO.Path.GetFileName(path);
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, leaf);
    }
}
