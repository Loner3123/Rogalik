#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.Video;
using TMPro;
using Ashbound.Audio;
using Ashbound.Core;
using Ashbound.Arena;
using Ashbound.Player;
using Ashbound.Weapons;
using Ashbound.Enemies;
using Ashbound.UI;

public static class GameBuilder
{
    private static TMP_FontAsset mainFont;
    private static Sprite panelSprite;
    private static Sprite btnSprite;
    private static Sprite barSprite;
    private static Material particleMat;
    private static VideoClip cheatsVideoClip;
    private static RenderTexture cheatsVideoRT;

    private class PrefabSet
    {
        public GameObject projectile;
        public GameObject enemy;
        public GameObject pickup;
        public GameObject floatingText;
        public GameObject explosionFx;
        public GameObject portal;
        public GameObject listBtn;
    }

    [MenuItem("Tools/Build ASHBOUND Roguelite + EXE")]
    public static void BuildAllAndCompile()
    {
        Debug.Log("=== [Ashbound] Starting full build ===");
        ConfigureProjectSettings();
        EnsureTMP();
        PrepareSpritesAndFonts();
        CreateHeroAnimator();
        var prefabs = CreatePrefabs();

        BuildMainMenuScene(prefabs);
        for (int i = 1; i <= 4; i++)
        {
            BuildStageScene(i, prefabs);
        }

        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene("Assets/Scenes/MainMenu.unity", true),
            new EditorBuildSettingsScene("Assets/Scenes/Stage_1.unity", true),
            new EditorBuildSettingsScene("Assets/Scenes/Stage_2.unity", true),
            new EditorBuildSettingsScene("Assets/Scenes/Stage_3.unity", true),
            new EditorBuildSettingsScene("Assets/Scenes/Stage_4.unity", true)
        };

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        string buildDir = "Z:/unity/Build_Ashbound";
        if (!Directory.Exists(buildDir)) Directory.CreateDirectory(buildDir);
        string exePath = buildDir + "/Ashbound.exe";

        var opts = new BuildPlayerOptions
        {
            scenes = new[]
            {
                "Assets/Scenes/MainMenu.unity",
                "Assets/Scenes/Stage_1.unity",
                "Assets/Scenes/Stage_2.unity",
                "Assets/Scenes/Stage_3.unity",
                "Assets/Scenes/Stage_4.unity"
            },
            locationPathName = exePath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.CleanBuildCache
        };

        var report = BuildPipeline.BuildPlayer(opts);
        Debug.Log("=== [Ashbound] Build finished: " + report.summary.result + " ===");
        if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
        {
            throw new Exception("Build failed: " + report.summary.result);
        }
    }

    private static void ConfigureProjectSettings()
    {
        PlayerSettings.productName = "Ashbound";
        PlayerSettings.companyName = "AshboundStudio";
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.resizableWindow = true;

        var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var tags = tagManager.FindProperty("tags");
        if (tags != null)
        {
            bool hasWall = false;
            for (int i = 0; i < tags.arraySize; i++)
            {
                if (tags.GetArrayElementAtIndex(i).stringValue == "Wall") hasWall = true;
            }
            if (!hasWall)
            {
                tags.InsertArrayElementAtIndex(tags.arraySize);
                tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = "Wall";
            }
        }

        var layers = tagManager.FindProperty("m_SortingLayers");
        string[] desired = { "Default", "Floor", "Interactables", "Characters", "Effects", "UI" };
        layers.ClearArray();
        for (int i = 0; i < desired.Length; i++)
        {
            layers.InsertArrayElementAtIndex(i);
            var e = layers.GetArrayElementAtIndex(i);
            e.FindPropertyRelative("name").stringValue = desired[i];
            e.FindPropertyRelative("uniqueID").intValue = i == 0 ? 0 : 1000 + i;
        }
        tagManager.ApplyModifiedProperties();
    }

    private static void EnsureTMP()
    {
        if (!Directory.Exists("Assets/TextMesh Pro"))
        {
            string pkg = "Library/PackageCache/com.unity.textmeshpro@3.0.7/Package Resources/TMP Essential Resources.unitypackage";
            if (File.Exists(pkg))
            {
                AssetDatabase.ImportPackage(pkg, false);
                AssetDatabase.Refresh();
            }
        }
    }

    private static void PrepareSpritesAndFonts()
    {
        AssetDatabase.Refresh();
        string[] pngs = Directory.GetFiles("Assets/ArtAssets", "*.png", SearchOption.AllDirectories);
        foreach (string p in pngs)
        {
            string up = p.Replace("\\", "/");
            var imp = AssetImporter.GetAtPath(up) as TextureImporter;
            if (imp == null) continue;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = up.Contains("/Floors/") ? 48f : 64f;
            bool smooth = up.Contains("DropShadow") || up.Contains("GlowRadial") || up.Contains("AuraRing") || up.Contains("Vignette");
            imp.filterMode = smooth ? FilterMode.Bilinear : FilterMode.Point;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            if (up.EndsWith("PixelPanel.png") || up.EndsWith("PixelBtn.png"))
            {
                imp.spriteBorder = new Vector4(8, 8, 8, 8);
            }
            imp.SaveAndReimport();
        }

        string fontAssetPath = "Assets/Fonts/Tahoma SDF.asset";
        mainFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(fontAssetPath);
        if (mainFont == null)
        {
            Font ttf = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/Tahoma.ttf");
            if (ttf != null)
            {
                mainFont = TMP_FontAsset.CreateFontAsset(ttf);
                mainFont.name = "Tahoma SDF";
                AssetDatabase.CreateAsset(mainFont, fontAssetPath);
                if (mainFont.material != null)
                {
                    mainFont.material.name = "Tahoma SDF Material";
                    AssetDatabase.AddObjectToAsset(mainFont.material, mainFont);
                }
                if (mainFont.atlasTexture != null)
                {
                    mainFont.atlasTexture.name = "Tahoma SDF Atlas";
                    AssetDatabase.AddObjectToAsset(mainFont.atlasTexture, mainFont);
                }
                EditorUtility.SetDirty(mainFont);
                AssetDatabase.SaveAssets();
            }
        }

        panelSprite = LoadSp("Assets/ArtAssets/UI/PixelPanel.png");
        btnSprite = LoadSp("Assets/ArtAssets/UI/PixelBtn.png");
        barSprite = LoadSp("Assets/ArtAssets/UI/BarFill.png");

        foreach (var dir in new[] { "Assets/Prefabs", "Assets/Prefabs/FX", "Assets/Prefabs/Actors", "Assets/Prefabs/Arena", "Assets/Prefabs/UI", "Assets/Animations", "Assets/Scenes", "Assets/Video" })
        {
            Directory.CreateDirectory(dir);
        }
        AssetDatabase.Refresh();

        cheatsVideoClip = AssetDatabase.LoadAssetAtPath<VideoClip>("Assets/Video/CheatsVideo.mp4");
        string rtPath = "Assets/Video/CheatsRT.renderTexture";
        cheatsVideoRT = AssetDatabase.LoadAssetAtPath<RenderTexture>(rtPath);
        if (cheatsVideoRT == null)
        {
            cheatsVideoRT = new RenderTexture(1280, 720, 0, RenderTextureFormat.ARGB32)
            {
                name = "CheatsRT",
                filterMode = FilterMode.Bilinear
            };
            cheatsVideoRT.Create();
            AssetDatabase.CreateAsset(cheatsVideoRT, rtPath);
            AssetDatabase.SaveAssets();
        }

        Texture2D pTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ArtAssets/UI/ParticlePixel.png");
        Shader sh = Shader.Find("Particles/Standard Unlit");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        particleMat = new Material(sh) { mainTexture = pTex };
        if (particleMat.HasProperty("_Mode")) particleMat.SetFloat("_Mode", 2f);
        if (AssetDatabase.LoadAssetAtPath<Material>("Assets/Prefabs/FX/PixelParticleMat.mat") != null)
        {
            AssetDatabase.DeleteAsset("Assets/Prefabs/FX/PixelParticleMat.mat");
        }
        AssetDatabase.CreateAsset(particleMat, "Assets/Prefabs/FX/PixelParticleMat.mat");
    }

    private static void CreateHeroAnimator()
    {
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath("Assets/Animations/HeroController.controller");
        ctrl.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);

        var idle = new AnimationClip { frameRate = 12 };
        idle.SetCurve("", typeof(Transform), "m_LocalScale.y", AnimationCurve.Constant(0f, 0.5f, 1f));
        var idleSet = AnimationUtility.GetAnimationClipSettings(idle); idleSet.loopTime = true; AnimationUtility.SetAnimationClipSettings(idle, idleSet);
        AssetDatabase.CreateAsset(idle, "Assets/Animations/HeroIdle.anim");

        var walk = new AnimationClip { frameRate = 24 };
        var curveY = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.125f, 1.09f), new Keyframe(0.25f, 0.94f), new Keyframe(0.375f, 1f));
        walk.SetCurve("", typeof(Transform), "m_LocalScale.y", curveY);
        var walkSet = AnimationUtility.GetAnimationClipSettings(walk); walkSet.loopTime = true; AnimationUtility.SetAnimationClipSettings(walk, walkSet);
        AssetDatabase.CreateAsset(walk, "Assets/Animations/HeroWalk.anim");

        var sm = ctrl.layers[0].stateMachine;
        var sIdle = sm.AddState("Idle"); sIdle.motion = idle;
        var sWalk = sm.AddState("Walk"); sWalk.motion = walk;
        sm.defaultState = sIdle;
        var t1 = sIdle.AddTransition(sWalk); t1.AddCondition(AnimatorConditionMode.If, 0, "IsMoving"); t1.hasExitTime = false; t1.duration = 0f;
        var t2 = sWalk.AddTransition(sIdle); t2.AddCondition(AnimatorConditionMode.IfNot, 0, "IsMoving"); t2.hasExitTime = false; t2.duration = 0f;
    }

    private static PrefabSet CreatePrefabs()
    {
        var set = new PrefabSet();

        // 1. Projectile Prefab
        var pr = new GameObject("ProjectilePrefab");
        var prSr = pr.AddComponent<SpriteRenderer>(); prSr.sortingLayerName = "Effects"; prSr.sortingOrder = 25;
        var prRb = pr.AddComponent<Rigidbody2D>(); prRb.gravityScale = 0f;
        var prCol = pr.AddComponent<CircleCollider2D>(); prCol.isTrigger = true; prCol.radius = 0.22f;
        pr.AddComponent<ProjectileBehaviour>();
        set.projectile = SavePrefab(pr, "Assets/Prefabs/FX/ProjectilePrefab.prefab");

        // 2. Enemy Prefab
        var en = new GameObject("EnemyPrefab");
        var enSr = en.AddComponent<SpriteRenderer>(); enSr.sortingLayerName = "Characters"; enSr.sortingOrder = 10;
        var enRb = en.AddComponent<Rigidbody2D>(); enRb.gravityScale = 0f; enRb.freezeRotation = true;
        var enCol = en.AddComponent<CircleCollider2D>(); enCol.radius = 0.36f;
        en.AddComponent<EnemyController>();
        AddChildSprite(en.transform, "Shadow", "Assets/ArtAssets/FX/DropShadow.png", "Floor", 2, new Vector3(0, -0.4f, 0), new Vector3(0.85f, 0.35f, 1f), new Color(0,0,0,0.6f));
        set.enemy = SavePrefab(en, "Assets/Prefabs/Actors/EnemyPrefab.prefab");

        // 3. Pickup Prefab
        var pk = new GameObject("PickupPrefab");
        var pkSr = pk.AddComponent<SpriteRenderer>(); pkSr.sortingLayerName = "Interactables"; pkSr.sortingOrder = 15;
        pk.AddComponent<PickupBehaviour>();
        set.pickup = SavePrefab(pk, "Assets/Prefabs/Arena/PickupPrefab.prefab");

        // 4. Floating Text Prefab
        var ft = new GameObject("FloatingTextPrefab");
        var tmp = ft.AddComponent<TextMeshPro>();
        tmp.font = mainFont; tmp.fontSize = 4.6f; tmp.alignment = TextAlignmentOptions.Center;
        tmp.sortingLayerID = SortingLayer.NameToID("Effects"); tmp.sortingOrder = 55;
        ft.GetComponent<RectTransform>().sizeDelta = new Vector2(4f, 1f);
        var ftfx = ft.AddComponent<FloatingTextFX>(); ftfx.tmp = tmp;
        set.floatingText = SavePrefab(ft, "Assets/Prefabs/FX/FloatingTextPrefab.prefab");

        // 5. Explosion ParticleSystem Prefab
        var ex = new GameObject("ExplosionFxPrefab");
        var ps = ex.AddComponent<ParticleSystem>();
        var m = ps.main; m.playOnAwake = false; m.loop = false; m.duration = 0.4f; m.startLifetime = 0.35f; m.startSpeed = 6.2f; m.startSize = 0.22f;
        var em = ps.emission; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 18) });
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.25f;
        var prd = ex.GetComponent<ParticleSystemRenderer>(); prd.material = particleMat; prd.sortingLayerName = "Effects"; prd.sortingOrder = 30;
        set.explosionFx = SavePrefab(ex, "Assets/Prefabs/FX/ExplosionFxPrefab.prefab");

        // 6. Portal Prefab
        var po = new GameObject("PortalPrefab");
        var poSr = po.AddComponent<SpriteRenderer>(); poSr.sprite = LoadSp("Assets/ArtAssets/Props/Prop_Portal.png"); poSr.sortingLayerName = "Interactables"; poSr.sortingOrder = 20;
        var poCol = po.AddComponent<CircleCollider2D>(); poCol.isTrigger = true; poCol.radius = 0.72f;
        po.AddComponent<ArenaInteractable>().kind = ArenaObjectKind.ExitPortal;
        AddChildSprite(po.transform, "PortalGlow", "Assets/ArtAssets/FX/GlowRadial.png", "Effects", -2, Vector3.zero, Vector3.one * 2.8f, new Color(0.45f, 0.85f, 1f, 0.42f));
        set.portal = SavePrefab(po, "Assets/Prefabs/Arena/PortalPrefab.prefab");

        // 7. UI List Button Prefab (fits 485px ScrollView cleanly with 68px height for wrapped text!)
        var lb = MakeBtn("ListBtnPrefab", null, "Item", Vector2.zero, new Vector2(465, 68), 14, TextAlignmentOptions.MidlineLeft);
        set.listBtn = SavePrefab(lb, "Assets/Prefabs/UI/ListBtnPrefab.prefab");

        return set;
    }

    private static void BuildMainMenuScene(PrefabSet prefabs)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        CreateEventSystem();

        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        camGo.transform.position = new Vector3(0, 0, -10);
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true; cam.orthographicSize = 5f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.07f, 0.05f, 0.10f, 1f);
        camGo.AddComponent<AudioListener>();

        new GameObject("GameSession").AddComponent<GameSession>();
        CreateAudioController();

        // Ambient Ash Particles
        var ash = new GameObject("MenuAshParticles");
        var aps = ash.AddComponent<ParticleSystem>();
        var am = aps.main; am.startLifetime = 4f; am.startSpeed = 0.8f; am.startSize = 0.12f; am.startColor = new Color(0.9f, 0.75f, 0.85f, 0.45f);
        var ashSh = aps.shape; ashSh.shapeType = ParticleSystemShapeType.Box; ashSh.scale = new Vector3(18, 10, 1);
        var ard = ash.GetComponent<ParticleSystemRenderer>(); ard.material = particleMat; ard.sortingLayerName = "Effects";

        var canvas = MakeCanvas("MenuCanvas");
        var ctrl = canvas.AddComponent<MainMenuController>();

        AddVignette(canvas.transform, 0.75f);
        MakeTMP("Title", canvas.transform, "<b>ASHBOUND</b>\n<size=22><color=#cc5566>Пепельный Предел — Pixel Action Roguelite</color></size>", 64, TextAlignmentOptions.Center, new Vector2(0, 235), new Vector2(900, 120));

        ctrl.profileSummaryText = MakeTMP("ProfileSummary", canvas.transform, "", 17, TextAlignmentOptions.Center, new Vector2(0, 148), new Vector2(960, 30));
        ctrl.selectedHeroText = MakeTMP("SelectedHero", canvas.transform, "", 16, TextAlignmentOptions.Center, new Vector2(0, 114), new Vector2(960, 30));
        ctrl.listButtonPrefab = prefabs.listBtn;

        var playB = MakeBtn("PlayBtn", canvas.transform, "<b>НАЧАТЬ ЗАБЕГ</b>", new Vector2(0, 54), new Vector2(340, 50));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(playB.GetComponent<Button>().onClick, ctrl.OnPlayClicked);

        var altarB = MakeBtn("AltarBtn", canvas.transform, "АЛТАРЬ И ГЕРОИ (МЕТА-ПРОКАЧКА)", new Vector2(0, -4), new Vector2(340, 42));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(altarB.GetComponent<Button>().onClick, ctrl.OnOpenAltarClicked);

        var bestB = MakeBtn("BestiaryBtn", canvas.transform, "БЕСТИАРИЙ И СТАТИСТИКА", new Vector2(0, -54), new Vector2(340, 42));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(bestB.GetComponent<Button>().onClick, ctrl.OnOpenBestiaryClicked);

        var guideB = MakeBtn("GuideBtn", canvas.transform, "УПРАВЛЕНИЕ И МЕХАНИКИ", new Vector2(0, -104), new Vector2(340, 42));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(guideB.GetComponent<Button>().onClick, ctrl.OnOpenGuideClicked);

        var settB = MakeBtn("SettingsBtn", canvas.transform, "НАСТРОЙКИ", new Vector2(0, -154), new Vector2(340, 42));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(settB.GetComponent<Button>().onClick, ctrl.OnOpenSettingsClicked);

        var cheatsB = MakeBtn("CheatsBtn", canvas.transform, "<color=#ffdd66>ЧИТЫ</color>", new Vector2(0, -204), new Vector2(340, 42));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(cheatsB.GetComponent<Button>().onClick, ctrl.OnCheatsClicked);

        var quitB = MakeBtn("QuitBtn", canvas.transform, "ВЫХОД", new Vector2(0, -258), new Vector2(340, 42));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(quitB.GetComponent<Button>().onClick, ctrl.OnQuitClicked);

        // Altar Panel (Heroes + Meta Upgrades)
        var altarP = MakePanel("AltarPanel", canvas.transform, Vector2.zero, new Vector2(1060, 580));
        ctrl.altarPanel = altarP;
        MakeTMP("AltarTitle", altarP.transform, "<b>АЛТАРЬ ПРОБУЖДЕНИЯ</b> — Постоянные улучшения и герои за Осколки Бездны", 20, TextAlignmentOptions.Center, new Vector2(0, 255), new Vector2(980, 36));
        MakeTMP("HHeader", altarP.transform, "<b>ГЕРОИ (4 класса):</b>", 16, TextAlignmentOptions.Left, new Vector2(-260, 210), new Vector2(470, 28));
        ctrl.heroesContainer = CreateScrollList(altarP.transform, "HeroesScroll", new Vector2(-260, 15), new Vector2(485, 355));
        MakeTMP("MHeader", altarP.transform, "<b>МЕТА-УЛУЧШЕНИЯ (навсегда):</b>", 16, TextAlignmentOptions.Left, new Vector2(260, 210), new Vector2(470, 28));
        ctrl.metaContainer = CreateScrollList(altarP.transform, "MetaScroll", new Vector2(260, 15), new Vector2(485, 355));
        var closeAltar = MakeBtn("CloseAltar", altarP.transform, "ЗАКРЫТЬ", new Vector2(0, -238), new Vector2(220, 42));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(closeAltar.GetComponent<Button>().onClick, ctrl.CloseAllSubPanels);
        altarP.SetActive(false);

        // Bestiary Panel (Scrollable!)
        var bestP = MakePanel("BestiaryPanel", canvas.transform, Vector2.zero, new Vector2(880, 540));
        ctrl.bestiaryPanel = bestP;
        MakeTMP("BestTitle", bestP.transform, "<b>БЕСТИАРИЙ И ХРОНИКА ЗАБЕГОВ</b>", 22, TextAlignmentOptions.Center, new Vector2(0, 232), new Vector2(820, 36));
        var bestCont = CreateScrollList(bestP.transform, "BestiaryScroll", new Vector2(0, 5), new Vector2(820, 395));
        var bestTxt = MakeTMP("BestBody", bestCont, "", 15, TextAlignmentOptions.TopLeft, Vector2.zero, new Vector2(790, 420));
        bestTxt.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        ctrl.bestiaryBodyText = bestTxt;
        var closeBest = MakeBtn("CloseBest", bestP.transform, "ЗАКРЫТЬ", new Vector2(0, -235), new Vector2(220, 40));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(closeBest.GetComponent<Button>().onClick, ctrl.CloseAllSubPanels);
        bestP.SetActive(false);

        // Guide Panel
        var gP = MakePanel("GuidePanel", canvas.transform, Vector2.zero, new Vector2(840, 500));
        ctrl.guidePanel = gP;
        MakeTMP("GuideTxt", gP.transform,
            "<b>КАК ИГРАТЬ (Vampire Survivors × Brotato × Nuclear Throne):</b>\n\n" +
            "• <b>WASD / Стрелки</b> — перемещение (все оружия бьют и целятся автоматически).\n" +
            "• <b>Пробел / Left Shift</b> — <b>Рывок</b> с неуязвимостью (проходит сквозь красные пули!).\n" +
            "• <b>[1 / 2 / 3]</b> или клик — выбор карты мутации/оружия при повышении уровня; <b>[R]</b> — переброс.\n" +
            "• <b>[Esc / P]</b> — пауза.\n\n" +
            "<b>СТРУКТУРА ЗАБЕГА И ПРОГРЕССА:</b>\n" +
            "• В каждом из <b>4 биомов</b> (по <b>10 минут</b> на зацикленной карте) переживите усиления орды каждые 2 минуты, сразите Босса и войдите в Портал.\n" +
            "• На аренах ломайте <b>Ящики</b>, взрывайте <b>Бочки</b>, собирайте <b>Золотые Сундуки</b> и активируйте <b>Алтари Крови</b>.\n" +
            "• Тратьте <b>Осколки Бездны</b> в Алтаре меню, открывайте новых героев и заходите в <b>LOOP</b> после победы!",
            17, TextAlignmentOptions.TopLeft, new Vector2(0, 15), new Vector2(780, 380));
        var closeG = MakeBtn("CloseGuide", gP.transform, "ЗАКРЫТЬ", new Vector2(0, -205), new Vector2(220, 42));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(closeG.GetComponent<Button>().onClick, ctrl.CloseAllSubPanels);
        gP.SetActive(false);

        ctrl.settingsPanel = BuildSettingsPanel(canvas.transform, ctrl.CloseAllSubPanels);
        ctrl.cheatsVideoPanel = BuildCheatsVideoPanel(canvas.transform, ctrl.CloseAllSubPanels);

        EditorSceneManager.SaveScene(scene, "Assets/Scenes/MainMenu.unity");
    }

    private static void BuildStageScene(int biomeIdx, PrefabSet prefabs)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        CreateEventSystem();

        // Camera
        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        camGo.transform.position = new Vector3(0, 0, -10);
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true; cam.orthographicSize = 5.6f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.05f, 0.04f, 0.08f, 1f);
        camGo.AddComponent<AudioListener>();
        var camRig = camGo.AddComponent<CameraRig2D>();
        camRig.infiniteWorld = true;

        // 3x3 Seamless Looping Floor Grid (each tile 28x28 = 1344px / 48 PPU -> 84x84 seamless arena)
        var floorRoot = new GameObject($"FloorGrid_Biome{biomeIdx}");
        var floorSp = LoadSp($"Assets/ArtAssets/Floors/Floor_Biome{biomeIdx}.png");
        var floorTileTransforms = new Transform[9];
        int ftIdx = 0;
        for (int iy = -1; iy <= 1; iy++)
        {
            for (int ix = -1; ix <= 1; ix++)
            {
                var tileGo = new GameObject($"FloorTile_{ix}_{iy}");
                tileGo.transform.SetParent(floorRoot.transform, false);
                tileGo.transform.position = new Vector3(ix * 28f, iy * 28f, 0f);
                var flSr = tileGo.AddComponent<SpriteRenderer>();
                flSr.sprite = floorSp;
                flSr.sortingLayerName = "Floor"; flSr.sortingOrder = -50;
                floorTileTransforms[ftIdx++] = tileGo.transform;
            }
        }

        // 12 Tactical Pillars distributed across the 84x84 looping world (wrapped automatically!)
        var pillarPositions = new[]
        {
            new Vector3(-7, 6, 0), new Vector3(7, 6, 0), new Vector3(-7, -6, 0), new Vector3(7, -6, 0),
            new Vector3(-22, 16, 0), new Vector3(22, 16, 0), new Vector3(-22, -16, 0), new Vector3(22, -16, 0),
            new Vector3(-32, 0, 0), new Vector3(32, 0, 0), new Vector3(0, 26, 0), new Vector3(0, -26, 0)
        };
        foreach (var p in pillarPositions)
        {
            var pil = new GameObject("Pillar") { tag = "Wall" };
            pil.transform.position = p;
            var psr = pil.AddComponent<SpriteRenderer>();
            psr.sprite = LoadSp($"Assets/ArtAssets/Props/Prop_Pillar_{biomeIdx}.png");
            psr.sortingLayerName = "Interactables"; psr.sortingOrder = 5;
            var pbc = pil.AddComponent<BoxCollider2D>();
            pbc.size = new Vector2(0.8f, 0.8f);
            pbc.isTrigger = false;
            pil.AddComponent<ArenaInteractable>().kind = ArenaObjectKind.Pillar;
            AddChildSprite(pil.transform, "Shadow", "Assets/ArtAssets/FX/DropShadow.png", "Floor", 1, new Vector3(0, -0.4f, 0), new Vector3(1f, 0.4f, 1f), new Color(0,0,0,0.6f));
        }

        // Crates, Explosive Barrels, Weapon Chests & Blood Shrines across the large 84x84 looping world
        var cratePositions = new[]
        {
            new Vector3(-4, 2, 0), new Vector3(4, -2, 0), new Vector3(-11, -8, 0), new Vector3(11, 8, 0),
            new Vector3(-18, 12, 0), new Vector3(18, -12, 0), new Vector3(-26, -22, 0), new Vector3(26, 22, 0),
            new Vector3(-35, 14, 0), new Vector3(35, -14, 0), new Vector3(-14, 30, 0), new Vector3(14, -30, 0)
        };
        foreach (var cp in cratePositions)
        {
            SpawnArenaProp("Crate", ArenaObjectKind.Crate, "Assets/ArtAssets/Props/Prop_Crate.png", cp, 15);
        }

        var barrelPositions = new[]
        {
            new Vector3(-3.5f, -3f, 0), new Vector3(3.8f, 3.2f, 0), new Vector3(-10, 8, 0), new Vector3(10, -8, 0),
            new Vector3(-20, -4, 0), new Vector3(20, 4, 0), new Vector3(-12, -24, 0), new Vector3(12, 24, 0),
            new Vector3(-30, 28, 0), new Vector3(30, -28, 0)
        };
        foreach (var bp in barrelPositions)
        {
            SpawnArenaProp("Barrel", ArenaObjectKind.ExplosiveBarrel, "Assets/ArtAssets/Props/Prop_Barrel.png", bp, 12);
        }

        var chestPositions = new[]
        {
            new Vector3(0f, -9.5f, 0), new Vector3(-24f, 6f, 0), new Vector3(24f, -6f, 0), new Vector3(0f, 34f, 0)
        };
        foreach (var chp in chestPositions)
        {
            SpawnArenaProp("WeaponChest", ArenaObjectKind.WeaponChest, "Assets/ArtAssets/Props/Prop_Chest.png", chp, 999);
        }

        var shrinePositions = new[]
        {
            new Vector3(0f, 9.5f, 0), new Vector3(25f, 20f, 0), new Vector3(-25f, -20f, 0)
        };
        foreach (var shp in shrinePositions)
        {
            var sh = SpawnArenaProp("BloodShrine", ArenaObjectKind.BloodShrine, "Assets/ArtAssets/Props/Prop_Shrine.png", shp, 999);
            AddChildSprite(sh.transform, "ShrineGlow", "Assets/ArtAssets/FX/GlowRadial.png", "Effects", -3, Vector3.zero, Vector3.one * 2.6f, new Color(0.95f, 0.2f, 0.32f, 0.38f));
        }

        // Player
        var player = new GameObject("Player") { tag = "Player" };
        var pSr = player.AddComponent<SpriteRenderer>();
        pSr.sprite = LoadSp("Assets/ArtAssets/Heroes/Hero_Gunslinger_0.png");
        pSr.sortingLayerName = "Characters"; pSr.sortingOrder = 20;
        var pCol = player.AddComponent<BoxCollider2D>(); pCol.size = new Vector2(0.55f, 0.55f);
        var pAnim = player.AddComponent<Animator>();
        pAnim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/HeroController.controller");
        var pCtrl = player.AddComponent<PlayerController>();
        pCtrl.spriteRenderer = pSr; pCtrl.animator = pAnim;
        player.AddComponent<WeaponSystem>();

        var dust = new GameObject("StepDust");
        dust.transform.SetParent(player.transform, false); dust.transform.localPosition = new Vector3(0, -0.35f, 0);
        var dps = dust.AddComponent<ParticleSystem>();
        var dm = dps.main; dm.startLifetime = 0.35f; dm.startSpeed = 0.5f; dm.startSize = 0.12f; dm.startColor = new Color(0.7f, 0.65f, 0.7f, 0.5f);
        var dem = dps.emission; dem.rateOverTime = 14f; dem.enabled = false;
        dust.GetComponent<ParticleSystemRenderer>().material = particleMat;
        dust.GetComponent<ParticleSystemRenderer>().sortingLayerName = "Effects";
        pCtrl.dustParticles = dps;

        AddChildSprite(player.transform, "Shadow", "Assets/ArtAssets/FX/DropShadow.png", "Floor", 5, new Vector3(0, -0.38f, 0), new Vector3(0.85f, 0.35f, 1f), new Color(0,0,0,0.65f));
        camRig.target = player.transform;

        // Ambient Biome Particle Ash/Embers attached to Camera so it follows across looping map
        var amb = new GameObject("AmbientBiomeParticles");
        amb.transform.SetParent(camGo.transform, false);
        amb.transform.localPosition = new Vector3(0, 0, 10f);
        var ambPs = amb.AddComponent<ParticleSystem>();
        var amMain = ambPs.main; amMain.startLifetime = 4f; amMain.startSpeed = 0.6f; amMain.startSize = 0.1f;
        amMain.simulationSpace = ParticleSystemSimulationSpace.Local;
        amMain.startColor = biomeIdx == 3 ? new Color(0.95f, 0.25f, 0.35f, 0.35f) : (biomeIdx == 4 ? new Color(0.7f, 0.35f, 1f, 0.38f) : new Color(0.85f, 0.8f, 0.78f, 0.3f));
        var amSh = ambPs.shape; amSh.shapeType = ParticleSystemShapeType.Box; amSh.scale = new Vector3(24, 16, 1);
        amb.GetComponent<ParticleSystemRenderer>().material = particleMat;
        amb.GetComponent<ParticleSystemRenderer>().sortingLayerName = "Effects";

        // Systems (AssetRegistry + ArenaDirector)
        var sys = new GameObject("GameSystems");
        PopulateRegistry(sys.AddComponent<AssetRegistry>(), prefabs);
        var dir = sys.AddComponent<ArenaDirector>();
        dir.biomeIndex = biomeIdx;
        dir.floorTiles = floorTileTransforms;

        // HUD Canvas
        BuildGameHUD();

        EditorSceneManager.SaveScene(scene, $"Assets/Scenes/Stage_{biomeIdx}.unity");
    }

    private static void BuildGameHUD()
    {
        var canvas = MakeCanvas("GameHUDCanvas");
        var hud = canvas.AddComponent<GameHUDController>();
        AddVignette(canvas.transform, 0.62f);

        // Top XP Bar
        hud.xpFill = MakeBar("XpBg", "XpFill", canvas.transform, new Vector2(0, 348), new Vector2(1240, 14), new Color(0.28f, 0.82f, 1f, 1f));
        hud.levelText = MakeTMP("LvText", canvas.transform, "УР. 1", 16, TextAlignmentOptions.Left, new Vector2(-575, 326), new Vector2(110, 24));

        // Top-Left HP / Dash / Weapons
        hud.hpFill = MakeBar("HpBg", "HpFill", canvas.transform, new Vector2(-470, 298), new Vector2(280, 20), new Color(0.86f, 0.16f, 0.24f, 1f));
        hud.hpText = MakeTMP("HpText", canvas.transform, "HP 100/100", 14, TextAlignmentOptions.Center, new Vector2(-470, 298), new Vector2(280, 20));
        hud.dashFill = MakeBar("DashBg", "DashFill", canvas.transform, new Vector2(-470, 272), new Vector2(280, 10), new Color(0.42f, 0.92f, 0.95f, 1f));
        hud.weaponsSummaryText = MakeTMP("WpnSummary", canvas.transform, "", 13, TextAlignmentOptions.Left, new Vector2(-290, 244), new Vector2(640, 30));

        // Top-Center Biome Timer & Top-Right Stats
        hud.biomeTimerText = MakeTMP("BiomeTimer", canvas.transform, "БИОМ 1 — 00:00 / 10:00 [Орда 1/5]", 19, TextAlignmentOptions.Center, new Vector2(-10, 318), new Vector2(540, 34));
        hud.biomeTimerText.enableAutoSizing = true; hud.biomeTimerText.fontSizeMin = 13f; hud.biomeTimerText.fontSizeMax = 19f;
        hud.statsCounterText = MakeTMP("StatsCounter", canvas.transform, "Убито: 0 | Осколки: +0", 16, TextAlignmentOptions.Right, new Vector2(445, 318), new Vector2(340, 28));
        hud.bannerText = MakeTMP("BannerText", canvas.transform, "", 24, TextAlignmentOptions.Center, new Vector2(0, 185), new Vector2(820, 44));
        hud.bannerText.gameObject.SetActive(false);

        // Boss Bar
        var bBar = MakePanel("BossBarRoot", canvas.transform, new Vector2(0, 265), new Vector2(560, 52));
        hud.bossBarRoot = bBar;
        hud.bossNameText = MakeTMP("BossName", bBar.transform, "BOSS", 15, TextAlignmentOptions.Center, new Vector2(0, 12), new Vector2(520, 22));
        hud.bossHpFill = MakeBar("BossHpBg", "BossHpFill", bBar.transform, new Vector2(0, -11), new Vector2(510, 14), new Color(0.92f, 0.14f, 0.25f, 1f));
        bBar.SetActive(false);

        // Draft Cards Panel (Level Up / Chest)
        var dPanel = MakePanel("DraftPanel", canvas.transform, Vector2.zero, new Vector2(960, 470));
        hud.draftPanel = dPanel;
        hud.draftTitleText = MakeTMP("DraftTitle", dPanel.transform, "УРОВЕНЬ ПОВЫШЕН!", 24, TextAlignmentOptions.Center, new Vector2(0, 185), new Vector2(880, 40));
        for (int i = 0; i < 3; i++)
        {
            var card = MakeBtn($"DraftCard_{i}", dPanel.transform, "", new Vector2((i - 1) * 295, 10), new Vector2(275, 290));
            hud.draftButtons[i] = card.GetComponent<Button>();
            hud.draftTexts[i] = card.GetComponentInChildren<TextMeshProUGUI>();
            UnityEditor.Events.UnityEventTools.AddIntPersistentListener(hud.draftButtons[i].onClick, hud.OnDraftCardClicked, i);
        }
        var rerollB = MakeBtn("RerollBtn", dPanel.transform, "ПЕРЕБРОСИТЬ [R]", new Vector2(0, -185), new Vector2(260, 44));
        hud.rerollBtn = rerollB.GetComponent<Button>();
        hud.rerollBtnText = rerollB.GetComponentInChildren<TextMeshProUGUI>();
        UnityEditor.Events.UnityEventTools.AddPersistentListener(hud.rerollBtn.onClick, hud.OnRerollClicked);
        dPanel.SetActive(false);

        // Pause Panel
        var pPanel = MakePanel("PausePanel", canvas.transform, Vector2.zero, new Vector2(420, 410));
        hud.pausePanel = pPanel;
        MakeTMP("PauseTitle", pPanel.transform, "<b>ПАУЗА</b>", 28, TextAlignmentOptions.Center, new Vector2(0, 158), new Vector2(360, 40));
        var resB = MakeBtn("ResumeBtn", pPanel.transform, "ПРОДОЛЖИТЬ", new Vector2(0, 92), new Vector2(260, 44));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(resB.GetComponent<Button>().onClick, hud.TogglePause);
        var pSettB = MakeBtn("PauseSettingsBtn", pPanel.transform, "НАСТРОЙКИ", new Vector2(0, 36), new Vector2(260, 42));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(pSettB.GetComponent<Button>().onClick, hud.OnOpenSettingsClicked);
        var pCheatB = MakeBtn("PauseCheatsBtn", pPanel.transform, "<color=#ffdd66>ЧИТЫ</color>", new Vector2(0, -20), new Vector2(260, 42));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(pCheatB.GetComponent<Button>().onClick, hud.OnCheatsClicked);
        var restB = MakeBtn("PauseRetryBtn", pPanel.transform, "ЗАНОВО", new Vector2(0, -76), new Vector2(260, 42));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(restB.GetComponent<Button>().onClick, hud.OnRetryClicked);
        var menuB = MakeBtn("PauseMenuBtn", pPanel.transform, "В ГЛАВНОЕ МЕНЮ", new Vector2(0, -132), new Vector2(260, 42));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(menuB.GetComponent<Button>().onClick, hud.OnMainMenuClicked);
        pPanel.SetActive(false);

        hud.settingsPanel = BuildSettingsPanel(canvas.transform, hud.OnCloseSettingsClicked);
        hud.cheatsVideoPanel = BuildCheatsVideoPanel(canvas.transform, hud.OnCloseCheatsClicked);

        // Game Over Panel
        var goP = MakePanel("GameOverPanel", canvas.transform, Vector2.zero, new Vector2(580, 360));
        hud.gameOverPanel = goP;
        MakeTMP("GOTitle", goP.transform, "<color=#ee3344><b>ВЫ ПАЛИ В БЕЗДНЕ</b></color>", 32, TextAlignmentOptions.Center, new Vector2(0, 115), new Vector2(520, 48));
        hud.gameOverStatsText = MakeTMP("GOStats", goP.transform, "", 18, TextAlignmentOptions.Center, new Vector2(0, 30), new Vector2(520, 95));
        var goRetry = MakeBtn("GORetryBtn", goP.transform, "ЗАНОВО", new Vector2(-120, -105), new Vector2(210, 48));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(goRetry.GetComponent<Button>().onClick, hud.OnRetryClicked);
        var goMenu = MakeBtn("GOMenuBtn", goP.transform, "АЛТАРЬ И МЕНЮ", new Vector2(120, -105), new Vector2(210, 48));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(goMenu.GetComponent<Button>().onClick, hud.OnMainMenuClicked);
        goP.SetActive(false);

        // Victory Panel (FF7 Fanfare + Loop Option)
        var vicP = MakePanel("VictoryPanel", canvas.transform, Vector2.zero, new Vector2(680, 420));
        hud.victoryPanel = vicP;
        MakeTMP("VicTitle", vicP.transform, "<color=#ffdd55><b>ПОБЕДА НАД ЗАТМЕНИЕМ!</b></color>", 32, TextAlignmentOptions.Center, new Vector2(0, 145), new Vector2(620, 50));
        hud.victoryStatsText = MakeTMP("VicStats", vicP.transform, "", 18, TextAlignmentOptions.Center, new Vector2(0, 20), new Vector2(620, 160));
        var loopB = MakeBtn("LoopBtn", vicP.transform, "<b>ВОЙТИ В LOOP (+1)</b>", new Vector2(-145, -135), new Vector2(250, 50));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(loopB.GetComponent<Button>().onClick, hud.OnEnterLoopClicked);
        var vicMenu = MakeBtn("VicMenuBtn", vicP.transform, "В МЕНЮ / АЛТАРЬ", new Vector2(145, -135), new Vector2(250, 50));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(vicMenu.GetComponent<Button>().onClick, hud.OnMainMenuClicked);
        vicP.SetActive(false);
    }

    private static void PopulateRegistry(AssetRegistry reg, PrefabSet prefabs)
    {
        reg.projectilePrefab = prefabs.projectile;
        reg.enemyPrefab = prefabs.enemy;
        reg.pickupPrefab = prefabs.pickup;
        reg.floatingTextPrefab = prefabs.floatingText;
        reg.explosionFxPrefab = prefabs.explosionFx;
        reg.portalPrefab = prefabs.portal;

        foreach (string p in Directory.GetFiles("Assets/ArtAssets", "*.png", SearchOption.AllDirectories))
        {
            string up = p.Replace("\\", "/");
            if (up.Contains("/Floors/") || up.Contains("/UI/")) continue;
            string key = Path.GetFileNameWithoutExtension(up);
            reg.sprites.Add(new SpriteEntry { key = key, sprite = LoadSp(up) });
        }
    }

    private static void CreateAudioController()
    {
        var go = new GameObject("AudioController");
        var ac = go.AddComponent<AudioController>();
        ac.menuMusic = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/BGM/Menu.mp3");
        ac.biomeMusic = new[]
        {
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/BGM/Biome1.mp3"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/BGM/Biome2.mp3"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/BGM/Biome3.mp3"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/BGM/Biome4.mp3")
        };
        ac.bossMusic = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/BGM/Boss.mp3");
        ac.victoryFanfare = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/BGM/Victory.mp3");

        foreach (string f in Directory.GetFiles("Assets/Audio/SFX"))
        {
            if (f.EndsWith(".meta")) continue;
            string up = f.Replace("\\", "/");
            string key = Path.GetFileNameWithoutExtension(up);
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(up);
            if (clip != null) ac.sfxList.Add(new NamedClip { key = key, clip = clip });
        }
    }

    private static GameObject SpawnArenaProp(string name, ArenaObjectKind kind, string spPath, Vector3 pos, float hp)
    {
        var go = new GameObject(name);
        go.transform.position = pos;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = LoadSp(spPath);
        sr.sortingLayerName = "Interactables"; sr.sortingOrder = 10;
        var col = go.AddComponent<BoxCollider2D>(); col.isTrigger = true; col.size = new Vector2(0.85f, 0.85f);
        var inter = go.AddComponent<ArenaInteractable>();
        inter.kind = kind; inter.hp = hp;
        AddChildSprite(go.transform, "Shadow", "Assets/ArtAssets/FX/DropShadow.png", "Floor", 2, new Vector3(0, -0.35f, 0), new Vector3(0.8f, 0.3f, 1f), new Color(0,0,0,0.55f));
        return go;
    }

    private static void CreateWall(string name, Vector3 pos, Vector2 size)
    {
        var go = new GameObject(name) { tag = "Wall" };
        go.transform.position = pos;
        go.AddComponent<BoxCollider2D>().size = size;
    }

    private static void AddChildSprite(Transform parent, string name, string path, string layer, int order, Vector3 offset, Vector3 scale, Color color)
    {
        var c = new GameObject(name);
        c.transform.SetParent(parent, false);
        c.transform.localPosition = offset;
        c.transform.localScale = scale;
        var sr = c.AddComponent<SpriteRenderer>();
        sr.sprite = LoadSp(path);
        sr.sortingLayerName = layer; sr.sortingOrder = order;
        sr.color = color;
    }

    private static Transform CreateScrollList(Transform parent, string name, Vector2 pos, Vector2 size)
    {
        var scrollGo = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Mask), typeof(ScrollRect));
        scrollGo.transform.SetParent(parent, false);
        var srt = scrollGo.GetComponent<RectTransform>(); srt.anchoredPosition = pos; srt.sizeDelta = size;
        scrollGo.GetComponent<Image>().color = new Color(0, 0, 0, 0.03f);
        scrollGo.GetComponent<Mask>().showMaskGraphic = false;

        var cont = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        cont.transform.SetParent(scrollGo.transform, false);
        var crt = cont.GetComponent<RectTransform>();
        crt.anchorMin = new Vector2(0, 1); crt.anchorMax = new Vector2(1, 1);
        crt.pivot = new Vector2(0.5f, 1); crt.anchoredPosition = Vector2.zero; crt.sizeDelta = Vector2.zero;
        var vlg = cont.GetComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(6, 6, 4, 4);
        vlg.spacing = 8f; vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = true; vlg.childForceExpandWidth = true;
        vlg.childControlHeight = false; vlg.childForceExpandHeight = false;
        cont.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var sr = scrollGo.GetComponent<ScrollRect>();
        sr.content = crt; sr.viewport = srt; sr.horizontal = false; sr.vertical = true; sr.scrollSensitivity = 28f;
        return cont.transform;
    }

    private static void AddVignette(Transform parent, float alpha)
    {
        var go = new GameObject("Vignette", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>(); rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        var img = go.GetComponent<Image>(); img.sprite = LoadSp("Assets/ArtAssets/UI/Vignette.png");
        img.color = new Color(1, 1, 1, alpha); img.raycastTarget = false;
    }

    private static void CreateEventSystem()
    {
        var es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<StandaloneInputModule>();
    }

    private static GameObject MakeCanvas(string name)
    {
        var go = new GameObject(name);
        var c = go.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay;
        var sc = go.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1280, 720); sc.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        return go;
    }

    private static GameObject MakePanel(string name, Transform parent, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>(); rt.anchoredPosition = pos; rt.sizeDelta = size;
        var img = go.GetComponent<Image>();
        img.sprite = panelSprite; img.type = Image.Type.Sliced; img.color = new Color(1f, 1f, 1f, 0.96f);
        return go;
    }

    private static TextMeshProUGUI MakeTMP(string name, Transform parent, string text, int size, TextAlignmentOptions align, Vector2 pos, Vector2 box)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>(); rt.anchoredPosition = pos; rt.sizeDelta = box;
        var tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.font = mainFont; tmp.text = text; tmp.fontSize = size; tmp.alignment = align;
        tmp.color = new Color(0.94f, 0.92f, 0.90f, 1f); tmp.enableWordWrapping = true;
        return tmp;
    }

    private static GameObject MakeBtn(string name, Transform parent, string text, Vector2 pos, Vector2 size, int maxFont = 16, TextAlignmentOptions align = TextAlignmentOptions.Center)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        if (parent != null) go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>(); rt.anchoredPosition = pos; rt.sizeDelta = size;
        var img = go.GetComponent<Image>();
        img.sprite = btnSprite; img.type = Image.Type.Sliced; img.color = Color.white;
        var btn = go.GetComponent<Button>();
        var cols = btn.colors;
        cols.normalColor = new Color(0.92f, 0.90f, 0.96f, 1f);
        cols.highlightedColor = new Color(1.25f, 0.88f, 0.92f, 1f);
        cols.pressedColor = new Color(0.75f, 0.35f, 0.42f, 1f);
        btn.colors = cols;

        var lblGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        lblGo.transform.SetParent(go.transform, false);
        var lrt = lblGo.GetComponent<RectTransform>();
        lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
        lrt.offsetMin = new Vector2(14, 8); lrt.offsetMax = new Vector2(-14, -8);
        var tmp = lblGo.GetComponent<TextMeshProUGUI>();
        tmp.font = mainFont; tmp.text = text; tmp.alignment = align;
        tmp.color = new Color(0.95f, 0.93f, 0.91f, 1f);
        tmp.enableWordWrapping = true;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 10.5f;
        tmp.fontSizeMax = maxFont;
        tmp.fontSize = maxFont;
        return go;
    }

    private static Image MakeBar(string bgName, string fillName, Transform parent, Vector2 pos, Vector2 size, Color fillCol)
    {
        var bg = new GameObject(bgName, typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(parent, false);
        var rt = bg.GetComponent<RectTransform>(); rt.anchoredPosition = pos; rt.sizeDelta = size;
        bg.GetComponent<Image>().color = new Color(0.06f, 0.04f, 0.09f, 0.95f);

        var fill = new GameObject(fillName, typeof(RectTransform), typeof(Image));
        fill.transform.SetParent(bg.transform, false);
        var frt = fill.GetComponent<RectTransform>(); frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one;
        frt.offsetMin = new Vector2(2, 2); frt.offsetMax = new Vector2(-2, -2);
        var img = fill.GetComponent<Image>();
        img.sprite = barSprite; img.type = Image.Type.Filled; img.fillMethod = Image.FillMethod.Horizontal;
        img.color = fillCol;
        return img;
    }

    private static GameObject BuildSettingsPanel(Transform parent, UnityEngine.Events.UnityAction onCloseAction)
    {
        var panel = MakePanel("SettingsPanel", parent, Vector2.zero, new Vector2(720, 520));
        var sp = panel.AddComponent<SettingsPanelController>();
        MakeTMP("SettingsTitle", panel.transform, "<b>НАСТРОЙКИ</b>", 24, TextAlignmentOptions.Center, new Vector2(0, 222), new Vector2(640, 38));

        (sp.masterSlider, sp.masterValueText) = MakeSliderRow("MasterRow", panel.transform, "ОБЩАЯ ГРОМКОСТЬ", new Vector2(0, 152));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(sp.masterSlider.onValueChanged, sp.OnMasterChanged);

        (sp.musicSlider, sp.musicValueText) = MakeSliderRow("MusicRow", panel.transform, "ГРОМКОСТЬ МУЗЫКИ", new Vector2(0, 98));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(sp.musicSlider.onValueChanged, sp.OnMusicChanged);

        (sp.sfxSlider, sp.sfxValueText) = MakeSliderRow("SfxRow", panel.transform, "ГРОМКОСТЬ ЭФФЕКТОВ (SFX)", new Vector2(0, 44));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(sp.sfxSlider.onValueChanged, sp.OnSfxChanged);

        sp.fullscreenValueText = MakeToggleRow("FullscreenRow", panel.transform, "РЕЖИМ ЭКРАНА", new Vector2(0, -18), sp.OnToggleFullscreen);
        sp.vsyncValueText = MakeToggleRow("VSyncRow", panel.transform, "ВЕРТИКАЛЬНАЯ СИНХР. (VSYNC)", new Vector2(0, -68), sp.OnToggleVSync);
        sp.shakeValueText = MakeToggleRow("ShakeRow", panel.transform, "ТРЯСКА КАМЕРЫ", new Vector2(0, -118), sp.OnToggleShake);
        sp.damageTextValueText = MakeToggleRow("DmgTextRow", panel.transform, "ЦИФРЫ УРОНА НА ВРАГАХ", new Vector2(0, -168), sp.OnToggleDamageNumbers);

        var resetB = MakeBtn("ResetSettingsBtn", panel.transform, "СБРОСИТЬ", new Vector2(-140, -225), new Vector2(210, 42));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(resetB.GetComponent<Button>().onClick, sp.OnResetDefaultsClicked);

        var closeB = MakeBtn("CloseSettingsBtn", panel.transform, "ЗАКРЫТЬ", new Vector2(140, -225), new Vector2(210, 42));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(closeB.GetComponent<Button>().onClick, onCloseAction);

        panel.SetActive(false);
        return panel;
    }

    private static (Slider slider, TextMeshProUGUI valueLabel) MakeSliderRow(string name, Transform parent, string label, Vector2 rowPos)
    {
        var row = new GameObject(name, typeof(RectTransform));
        row.transform.SetParent(parent, false);
        var rrt = row.GetComponent<RectTransform>(); rrt.anchoredPosition = rowPos; rrt.sizeDelta = new Vector2(660, 42);

        MakeTMP("Lbl", row.transform, label, 16, TextAlignmentOptions.Left, new Vector2(-190, 0), new Vector2(270, 34));

        var sGo = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
        sGo.transform.SetParent(row.transform, false);
        var srt = sGo.GetComponent<RectTransform>(); srt.anchoredPosition = new Vector2(90, 0); srt.sizeDelta = new Vector2(240, 24);

        var bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(sGo.transform, false);
        var bgrt = bg.GetComponent<RectTransform>();
        bgrt.anchorMin = new Vector2(0, 0.25f); bgrt.anchorMax = new Vector2(1, 0.75f);
        bgrt.offsetMin = Vector2.zero; bgrt.offsetMax = Vector2.zero;
        var bgImg = bg.GetComponent<Image>(); bgImg.sprite = barSprite; bgImg.color = new Color(0.10f, 0.08f, 0.14f, 0.96f);

        var fillArea = new GameObject("Fill Area", typeof(RectTransform));
        fillArea.transform.SetParent(sGo.transform, false);
        var fart = fillArea.GetComponent<RectTransform>();
        fart.anchorMin = new Vector2(0, 0.25f); fart.anchorMax = new Vector2(1, 0.75f);
        fart.offsetMin = new Vector2(4, 0); fart.offsetMax = new Vector2(-4, 0);

        var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fill.transform.SetParent(fillArea.transform, false);
        var frt = fill.GetComponent<RectTransform>(); frt.sizeDelta = new Vector2(8, 0);
        var fImg = fill.GetComponent<Image>(); fImg.sprite = barSprite; fImg.color = new Color(0.84f, 0.25f, 0.36f, 1f);

        var handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
        handleArea.transform.SetParent(sGo.transform, false);
        var hart = handleArea.GetComponent<RectTransform>();
        hart.anchorMin = Vector2.zero; hart.anchorMax = Vector2.one;
        hart.offsetMin = new Vector2(10, 0); hart.offsetMax = new Vector2(-10, 0);

        var handle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
        handle.transform.SetParent(handleArea.transform, false);
        var hrt = handle.GetComponent<RectTransform>(); hrt.sizeDelta = new Vector2(18, 26);
        var hImg = handle.GetComponent<Image>(); hImg.sprite = barSprite; hImg.color = new Color(0.95f, 0.90f, 0.88f, 1f);

        var slider = sGo.GetComponent<Slider>();
        slider.targetGraphic = hImg;
        slider.fillRect = frt;
        slider.handleRect = hrt;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;

        var valTxt = MakeTMP("Val", row.transform, "100%", 16, TextAlignmentOptions.Right, new Vector2(270, 0), new Vector2(85, 34));
        return (slider, valTxt);
    }

    private static TextMeshProUGUI MakeToggleRow(string name, Transform parent, string label, Vector2 rowPos, UnityEngine.Events.UnityAction onToggle)
    {
        var row = new GameObject(name, typeof(RectTransform));
        row.transform.SetParent(parent, false);
        var rrt = row.GetComponent<RectTransform>(); rrt.anchoredPosition = rowPos; rrt.sizeDelta = new Vector2(660, 42);

        MakeTMP("Lbl", row.transform, label, 16, TextAlignmentOptions.Left, new Vector2(-155, 0), new Vector2(340, 34));
        var btn = MakeBtn("ToggleBtn", row.transform, "ВКЛ", new Vector2(175, 0), new Vector2(250, 40), 14, TextAlignmentOptions.Center);
        UnityEditor.Events.UnityEventTools.AddPersistentListener(btn.GetComponent<Button>().onClick, onToggle);
        return btn.GetComponentInChildren<TextMeshProUGUI>();
    }

    private static CheatsVideoController BuildCheatsVideoPanel(Transform parent, UnityEngine.Events.UnityAction onCloseAction)
    {
        var panel = new GameObject("CheatsVideoPanel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(parent, false);
        var prt = panel.GetComponent<RectTransform>();
        prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one;
        prt.offsetMin = Vector2.zero; prt.offsetMax = Vector2.zero;
        panel.GetComponent<Image>().color = new Color(0.03f, 0.02f, 0.05f, 0.96f);

        var scrGo = new GameObject("VideoScreen", typeof(RectTransform), typeof(RawImage));
        scrGo.transform.SetParent(panel.transform, false);
        var srt = scrGo.GetComponent<RectTransform>();
        srt.anchoredPosition = new Vector2(0, 22);
        srt.sizeDelta = new Vector2(1080, 608);
        var rawImg = scrGo.GetComponent<RawImage>();
        rawImg.texture = cheatsVideoRT;
        rawImg.color = Color.white;

        var aud = panel.AddComponent<AudioSource>();
        aud.playOnAwake = false;
        aud.loop = false;

        var vp = panel.AddComponent<VideoPlayer>();
        vp.playOnAwake = false;
        vp.isLooping = true;
        vp.clip = cheatsVideoClip;
        vp.renderMode = VideoRenderMode.RenderTexture;
        vp.targetTexture = cheatsVideoRT;
        vp.aspectRatio = VideoAspectRatio.FitInside;
        vp.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
        vp.audioOutputMode = VideoAudioOutputMode.AudioSource;
        vp.EnableAudioTrack(0, true);
        vp.SetTargetAudioSource(0, aud);

        var ctrl = panel.AddComponent<CheatsVideoController>();
        ctrl.videoPlayer = vp;
        ctrl.audioSource = aud;
        ctrl.rawImage = rawImg;
        ctrl.targetTexture = cheatsVideoRT;

        var closeBtn = MakeBtn("CloseCheatsVideoBtn", panel.transform, "ЗАКРЫТЬ [Esc]", new Vector2(0, -318), new Vector2(240, 44));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(closeBtn.GetComponent<Button>().onClick, onCloseAction);

        panel.SetActive(false);
        return ctrl;
    }

    private static GameObject SavePrefab(GameObject go, string path)
    {
        var saved = PrefabUtility.SaveAsPrefabAsset(go, path);
        UnityEngine.Object.DestroyImmediate(go);
        return saved;
    }

    private static Sprite LoadSp(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);
}
#endif
