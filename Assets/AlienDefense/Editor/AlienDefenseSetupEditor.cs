#if UNITY_EDITOR
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace AlienDefenseMR.Editor
{
    /// <summary>
    /// One-click generator for Command Desk / Alien Defense MR:
    /// Automatically detects & attaches your 3D models from Assets/AlienDefense/Models/
    /// (auto-scaling and grounding them to tabletop scale!), falls back to primitives for any missing ones,
    /// and builds all prefabs + the ready-to-play MR scene.
    /// Menu: Tools -> Alien Defense MR -> Build Prefabs & Setup Scene
    /// </summary>
    public static class AlienDefenseSetupEditor
    {
        const string RootDir = "Assets/AlienDefense";
        const string ModelDir = RootDir + "/Models";
        const string IconDir = RootDir + "/Icons";
        const string MatDir = RootDir + "/Materials";
        const string PrefabDir = RootDir + "/Prefabs";
        const string SceneDir = RootDir + "/Scenes";
        const string ScenePath = SceneDir + "/AlienDefenseMR.unity";

        static TMP_FontAsset s_RussianFont;
        static Sprite s_HoloPanelSprite;
        static Sprite s_HoloCardSprite;
        static Sprite s_HoloButtonSprite;
        static Sprite s_HoloBadgeSprite;

        public static void BatchBuildWindowsExe()
        {
            string outDir = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.Desktop), "трояны майнеры", "CommandDesk_PC");
            Directory.CreateDirectory(outDir);
            string exePath = Path.Combine(outDir, "CommandDesk.exe");

            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);

            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(opts);
            Debug.Log($"[BatchBuildWindowsExe] Result: {report.summary.result}, Errors: {report.summary.totalErrors}, Path: {exePath}");
            if (report.summary.result != BuildResult.Succeeded)
                EditorApplication.Exit(1);
        }

        public static void BatchBuildQuest3Apk()
        {
            // Rebuild scene silently first so latest scripts/prefabs/MRPassthroughBootstrap are included
            BuildAllSilent();

            string outDir = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.Desktop), "трояны майнеры");
            Directory.CreateDirectory(outDir);
            string finalApkPath = Path.Combine(outDir, "CommandDesk_Quest3.apk");

            // Build to a pure-ASCII path first so Android Gradle/NDK never rejects Cyrillic folders
            string asciiTempApk = Path.Combine(Path.GetTempPath(), "CommandDesk_Quest3.apk");

            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = asciiTempApk,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(opts);
            Debug.Log($"[BatchBuildQuest3Apk] Result: {report.summary.result}, Errors: {report.summary.totalErrors}");
            if (report.summary.result != BuildResult.Succeeded)
            {
                EditorApplication.Exit(1);
                return;
            }

            File.Copy(asciiTempApk, finalApkPath, true);
            Debug.Log($"[BatchBuildQuest3Apk] Copied APK to: {finalApkPath}");
        }

        [MenuItem("Tools/Alien Defense MR/Build Quest 3 APK (Desktop\\трояны майнеры)")]
        public static void BuildQuest3Apk()
        {
            string outDir = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.Desktop), "трояны майнеры");
            Directory.CreateDirectory(outDir);
            string apkPath = Path.Combine(outDir, "CommandDesk_Quest3.apk");

            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = apkPath,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(opts);
            if (report.summary.result == BuildResult.Succeeded)
            {
                EditorUtility.DisplayDialog("APK готов!", $"Сборка для Meta Quest 3 готова:\n{apkPath}", "Отлично");
                EditorUtility.RevealInFinder(apkPath);
            }
            else
            {
                EditorUtility.DisplayDialog("Ошибка сборки APK", $"Статус: {report.summary.result}. Подробности в Console.", "ОК");
            }
        }

        [MenuItem("Tools/Alien Defense MR/Build Windows EXE (Desktop\\трояны майнеры)")]
        public static void BuildWindowsExe()
        {
            string outDir = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.Desktop), "трояны майнеры", "CommandDesk_PC");
            Directory.CreateDirectory(outDir);
            string exePath = Path.Combine(outDir, "CommandDesk.exe");

            // Use Mono on Windows so Visual Studio C++ IL2CPP toolchain is not required
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);

            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(opts);
            if (report.summary.result == BuildResult.Succeeded)
            {
                EditorUtility.DisplayDialog("Windows билд готов!", $"Сборка для ПК готова:\n{exePath}", "Отлично");
                EditorUtility.RevealInFinder(exePath);
            }
            else
            {
                EditorUtility.DisplayDialog("Ошибка сборки EXE", $"Статус: {report.summary.result}. Подробности в Console.", "ОК");
            }
        }

        [MenuItem("Tools/Alien Defense MR/Build Prefabs && Setup Scene")]
        public static void BuildAll()
        {
            int attachedModels = BuildAllSilent();

            EditorUtility.DisplayDialog(
                "Command Desk / Alien Defense MR — Готово!",
                $"Все префабы и сцена AlienDefenseMR.unity успешно собраны!\n" +
                $"Подключено 3D-моделей из Meshy: {attachedModels} из 6.\n\n" +
                "• Нажмите Play -> откроется главное меню\n" +
                "• В меню доступны: Стена (20), Солдат (40), Пушка (50), Крио (65), Лазер (80), Ракетница (95)\n" +
                "• ПКМ (в редакторе) или удар рукой (в шлеме) — бить врагов и тарелки!",
                "Отлично");
        }

        public static int BuildAllSilent()
        {
            EnsureFolders();
            s_RussianFont = GetOrCreateRussianFontAsset();
            s_HoloPanelSprite = GetOrCreateRoundedSprite("UI_HoloPanel_v2.png", 160, 28, 3, new Color(0.05f, 0.09f, 0.17f, 0.92f), new Color(0.22f, 0.88f, 1f, 0.95f), true);
            s_HoloCardSprite = GetOrCreateRoundedSprite("UI_HoloCard_v2.png", 128, 18, 2, new Color(0.09f, 0.15f, 0.25f, 0.94f), new Color(0.28f, 0.72f, 0.95f, 0.55f), false);
            s_HoloButtonSprite = GetOrCreateRoundedSprite("UI_HoloBtn_v2.png", 128, 20, 2, new Color(1f, 1f, 1f, 1f), new Color(1f, 1f, 1f, 0.55f), false);
            s_HoloBadgeSprite = GetOrCreateRoundedSprite("UI_HoloBadge_v2.png", 64, 14, 1, new Color(0.03f, 0.08f, 0.15f, 0.92f), new Color(0.32f, 0.92f, 1f, 0.65f), false);

            // 1. Materials
            Material matCore = CreateMaterial("Mat_CoreFlag", new Color(0.1f, 0.85f, 1f), true);
            Material matDarkMetal = CreateMaterial("Mat_DarkMetal", new Color(0.18f, 0.2f, 0.24f), false);
            Material matWall = CreateMaterial("Mat_DefenseWall", new Color(0.18f, 0.65f, 0.95f), true);
            Material matCannon = CreateMaterial("Mat_Cannon", new Color(0.95f, 0.55f, 0.1f), true);
            Material matLaser = CreateMaterial("Mat_Laser", new Color(0.95f, 0.15f, 0.35f), true);
            Material matCryo = CreateMaterial("Mat_Cryo", new Color(0.25f, 0.8f, 1f), true);
            Material matRocket = CreateMaterial("Mat_Rocket", new Color(0.45f, 0.55f, 0.25f), false);
            Material matMarine = CreateMaterial("Mat_SpaceMarine", new Color(0.25f, 0.65f, 0.98f), false);
            Material matProjectile = CreateMaterial("Mat_Projectile", new Color(1f, 0.85f, 0.15f), true);
            Material matRocketProj = CreateMaterial("Mat_RocketProj", new Color(1f, 0.32f, 0.08f), true);
            Material matRunner = CreateMaterial("Mat_AlienRunner", new Color(0.25f, 0.92f, 0.28f), false);
            Material matTank = CreateMaterial("Mat_AlienTank", new Color(0.58f, 0.22f, 0.88f), false);
            Material matBoss = CreateMaterial("Mat_AlienBoss", new Color(0.95f, 0.12f, 0.25f), true);
            Material matAlienEye = CreateMaterial("Mat_AlienEye", new Color(1f, 0.92f, 0.15f), true);
            Material matSaucer = CreateMaterial("Mat_FlyingSaucer", new Color(0.75f, 0.8f, 0.9f), false);
            Material matSaucerDome = CreateMaterial("Mat_SaucerDome", new Color(0.3f, 1f, 0.5f), true);
            Material matSurfacePortal = CreateMaterial("Mat_SurfacePortal", new Color(0.75f, 0.15f, 1f), true);
            Material matWallPortal = CreateMaterial("Mat_WallPortal", new Color(0.15f, 0.45f, 1f), true);
            Material matHpGreen = CreateMaterial("Mat_HpGreen", new Color(0.2f, 0.95f, 0.3f), true);
            Material matPlayZone = CreateTransparentMaterial("Mat_PlayZone", new Color(0.15f, 0.85f, 1f, 0.16f));
            Material matGhostValid = CreateTransparentMaterial("Mat_GhostValid", new Color(0.1f, 1f, 0.35f, 0.45f));
            Material matGhostInvalid = CreateTransparentMaterial("Mat_GhostInvalid", new Color(1f, 0.15f, 0.15f, 0.45f));
            Material matTable = CreateMaterial("Mat_EditorTable", new Color(0.36f, 0.27f, 0.2f), false);

            // 2. Prefabs (auto-using Meshy GLB models from Assets/AlienDefense/Models/ when present!)
            int attachedModels = 0;

            GameObject corePrefab = BuildCoreFlagPrefab(matDarkMetal, matCore, matHpGreen, matPlayZone, ref attachedModels);
            GameObject wallPrefab = BuildWallPrefab(matDarkMetal, matWall, matHpGreen);
            GameObject projPrefab = BuildProjectilePrefab("TurretProjectile", matProjectile, false);
            GameObject rocketProjPrefab = BuildProjectilePrefab("RocketProjectile", matRocketProj, true);

            GameObject cannonPrefab = BuildCannonPrefab(matDarkMetal, matCannon, projPrefab, ref attachedModels);
            GameObject laserPrefab = BuildLaserPrefab(matDarkMetal, matLaser, ref attachedModels);
            GameObject cryoPrefab = BuildCryoPrefab(matDarkMetal, matCryo, matGhostValid, ref attachedModels);
            GameObject rocketPrefab = BuildRocketPrefab(matDarkMetal, matRocket, rocketProjPrefab, ref attachedModels);
            GameObject marinePrefab = BuildSpaceMarinePrefab(matMarine, projPrefab, ref attachedModels);
            GameObject engineerPrefab = BuildSpaceEngineerPrefab(matHpGreen, ref attachedModels);
            GameObject sniperPrefab = BuildSniperPrefab(matCore, ref attachedModels);

            GameObject runnerPrefab = BuildGroundAlienPrefab("AlienRunner", "AlienInsectoidModel.glb", EnemyKind.GroundRunner, 0.068f, 45f, 0.17f, 4f, 6, 20, 1.0f, matRunner, matAlienEye, matHpGreen, ref attachedModels);
            GameObject invaderPrefab = BuildGroundAlienPrefab("AlienInvader", "AlienInvaderModel.glb", EnemyKind.GroundInvader, 0.095f, 72f, 0.135f, 6f, 9, 30, 1.2f, matRunner, matAlienEye, matHpGreen, ref attachedModels);
            GameObject tankPrefab = BuildGroundAlienPrefab("AlienTank", "AlienBruteModel.glb", EnemyKind.GroundTank, 0.135f, 185f, 0.09f, 13f, 15, 55, 2.2f, matTank, matAlienEye, matHpGreen, ref attachedModels);
            GameObject bossPrefab = BuildGroundAlienPrefab("AlienBoss", "AlienBruteModel.glb", EnemyKind.GroundBoss, 0.195f, 540f, 0.08f, 22f, 45, 250, 3.5f, matBoss, matAlienEye, matHpGreen, ref attachedModels);
            GameObject saucerPrefab = BuildFlyingSaucerPrefab("FlyingSaucer", "FlyingSaucerModel.glb", EnemyKind.FlyingSaucer, 0.095f, 55f, 0.155f, 6f, 10, 35, matSaucer, matSaucerDome, matHpGreen, ref attachedModels);
            GameObject armoredSaucerPrefab = BuildFlyingSaucerPrefab("ArmoredSaucer", "ArmoredSaucerModel.glb", EnemyKind.ArmoredSaucer, 0.115f, 125f, 0.13f, 13f, 16, 65, matBoss, matSaucerDome, matHpGreen, ref attachedModels);

            GameObject surfacePortalPrefab = BuildPortalPrefab("SurfacePortal", "SurfacePortalModel.glb", PortalKind.Surface, matSurfacePortal, matDarkMetal, ref attachedModels);
            GameObject wallPortalPrefab = BuildPortalPrefab("WallPortal", "WallPortalModel.glb", PortalKind.Wall, matWallPortal, matDarkMetal, ref attachedModels);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 3. Build Scene
            BuildScene(
                corePrefab, wallPrefab, cannonPrefab, laserPrefab, cryoPrefab, rocketPrefab, marinePrefab, engineerPrefab, sniperPrefab,
                runnerPrefab, invaderPrefab, tankPrefab, bossPrefab, saucerPrefab, armoredSaucerPrefab,
                surfacePortalPrefab, wallPortalPrefab,
                matGhostValid, matGhostInvalid, matTable);

            Debug.Log($"[CommandDesk] Prefabs and Scene generated at {ScenePath}. Attached 3D models: {attachedModels}");
            return attachedModels;
        }

        static void EnsureFolders()
        {
            Directory.CreateDirectory(ModelDir);
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(PrefabDir);
            Directory.CreateDirectory(SceneDir);
        }

        /// <summary>
        /// Loads a 3D model (.glb / .fbx) from Assets/AlienDefense/Models/, instantiates it under parent,
        /// scales it to targetHeight, and places its bottom flush at local y = 0.
        /// </summary>
        static GameObject TryAttachNormalizedModel(Transform parent, string fileName, float targetHeight, ref int attachedCount)
        {
            string path = $"{ModelDir}/{fileName}";
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null) return null;

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            if (inst == null) inst = Object.Instantiate(asset, parent);
            inst.name = Path.GetFileNameWithoutExtension(fileName);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            // Remove any colliders inside imported model so prefab's root collider handles hits cleanly
            foreach (var c in inst.GetComponentsInChildren<Collider>())
                Object.DestroyImmediate(c);

            var renderers = inst.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                Bounds combined = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                    combined.Encapsulate(renderers[i].bounds);

                float currentHeight = Mathf.Max(0.001f, combined.size.y);
                float scaleFactor = targetHeight / currentHeight;
                inst.transform.localScale = Vector3.one * scaleFactor;

                // Recompute bounds after scaling and align bottom to y = 0, centered on X/Z
                renderers = inst.GetComponentsInChildren<Renderer>();
                combined = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                    combined.Encapsulate(renderers[i].bounds);

                Vector3 worldOffset = parent.position - new Vector3(combined.center.x, combined.min.y, combined.center.z);
                inst.transform.position += worldOffset;
            }

            attachedCount++;
            return inst;
        }

        static Material CreateMaterial(string name, Color color, bool emissive)
        {
            string path = $"{MatDir}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(shader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else mat.color = color;

            if (emissive && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * 1.35f);
            }

            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        static Material CreateTransparentMaterial(string name, Color color)
        {
            string path = $"{MatDir}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard");
            Material mat = new Material(shader);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else mat.color = color;
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.renderQueue = 3000;

            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        static GameObject BuildCoreFlagPrefab(Material matBase, Material matCore, Material matHp, Material matZone, ref int attached)
        {
            var root = new GameObject("CoreFlag");

            GameObject model = TryAttachNormalizedModel(root.transform, "CoreFlagModel.glb", 0.21f, ref attached);
            Transform crystalTransform = null;
            Renderer coreRenderer = null;

            if (model != null)
            {
                coreRenderer = model.GetComponentInChildren<Renderer>();
            }
            else
            {
                CreatePrimitiveChild(root.transform, "Pedestal", PrimitiveType.Cylinder,
                    new Vector3(0, 0.015f, 0), new Vector3(0.11f, 0.015f, 0.11f), matBase, false);
                CreatePrimitiveChild(root.transform, "FlagPole", PrimitiveType.Cylinder,
                    new Vector3(0, 0.09f, 0), new Vector3(0.012f, 0.08f, 0.012f), matBase, false);
                CreatePrimitiveChild(root.transform, "FlagBanner", PrimitiveType.Cube,
                    new Vector3(0.04f, 0.145f, 0), new Vector3(0.075f, 0.045f, 0.008f), matCore, false);
                var crystal = CreatePrimitiveChild(root.transform, "Crystal", PrimitiveType.Cube,
                    new Vector3(0, 0.19f, 0), new Vector3(0.032f, 0.032f, 0.032f), matCore, false);
                crystal.transform.localRotation = Quaternion.Euler(45f, 45f, 0f);
                crystalTransform = crystal.transform;
                coreRenderer = crystal.GetComponent<Renderer>();
            }

            Transform hpFill = null;
            BuildCommandDeskHUDChild(root.transform);

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.10f, 0);
            col.size = new Vector3(0.12f, 0.20f, 0.12f);

            var core = root.AddComponent<CoreFlag>();
            var so = new SerializedObject(core);
            so.FindProperty("rotatingCrystal").objectReferenceValue = crystalTransform;
            so.FindProperty("healthBarFill").objectReferenceValue = hpFill;
            so.FindProperty("coreRenderer").objectReferenceValue = coreRenderer;
            so.ApplyModifiedPropertiesWithoutUndo();

            return SaveAndDestroy(root, "CoreFlag");
        }

        static void BuildCommandDeskHUDChild(Transform parent)
        {
            var hudGo = new GameObject("CommandDeskHUD");
            hudGo.transform.SetParent(parent, false);
            hudGo.transform.localPosition = new Vector3(0, 0.36f, 0);
            hudGo.transform.localScale = Vector3.one * 0.00075f;

            var canvas = hudGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            hudGo.GetComponent<RectTransform>().sizeDelta = new Vector2(400f, 175f);

            var bg = new GameObject("Panel");
            bg.transform.SetParent(hudGo.transform, false);
            var bgRect = bg.AddComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = Vector2.zero;
            bgRect.offsetMax = Vector2.zero;
            var hudBgImg = bg.AddComponent<Image>();
            hudBgImg.color = Color.white;
            if (s_HoloPanelSprite != null)
            {
                hudBgImg.sprite = s_HoloPanelSprite;
                hudBgImg.type = Image.Type.Sliced;
            }
            else
            {
                hudBgImg.color = new Color(0.04f, 0.1f, 0.18f, 0.88f);
            }

            var vlg = bg.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(14, 14, 10, 10);
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;

            TMP_Text hpText = CreateLabel(bg.transform, "HpText", "ЯДРО: 100/100", 20, FontStyles.Bold, Color.white, 26f);

            var barBg = new GameObject("HpBarBg");
            barBg.transform.SetParent(bg.transform, false);
            barBg.AddComponent<RectTransform>().sizeDelta = new Vector2(0, 18f);
            barBg.AddComponent<Image>().color = new Color(0.15f, 0.18f, 0.22f, 1f);

            var barFillGo = new GameObject("HpBarFill");
            barFillGo.transform.SetParent(barBg.transform, false);
            var fillRect = barFillGo.AddComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            var fillImg = barFillGo.AddComponent<Image>();
            fillImg.color = new Color(0.15f, 0.9f, 0.4f);
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;

            var infoRow = CreateHorizontalRow(bg.transform, "InfoRow", 28f);
            TMP_Text waveTxt = CreateLabel(infoRow.transform, "WaveTxt", "ВОЛНА: 0/10", 18, FontStyles.Bold, new Color(0.35f, 0.9f, 1f), 26f);
            TMP_Text resTxt = CreateLabel(infoRow.transform, "ResTxt", "РЕСУРСЫ: 150", 18, FontStyles.Bold, new Color(1f, 0.88f, 0.35f), 26f);
            TMP_Text phaseTxt = CreateLabel(bg.transform, "PhaseTxt", "ДО ВОЛНЫ: 25 с", 20, FontStyles.Bold, Color.white, 28f);

            var hud = hudGo.AddComponent<CommandDeskHUD>();
            var so = new SerializedObject(hud);
            so.FindProperty("hpBarFill").objectReferenceValue = fillImg;
            so.FindProperty("hpText").objectReferenceValue = hpText;
            so.FindProperty("waveText").objectReferenceValue = waveTxt;
            so.FindProperty("resourcesText").objectReferenceValue = resTxt;
            so.FindProperty("phaseTimerOrEnemiesText").objectReferenceValue = phaseTxt;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static GameObject BuildWallPrefab(Material matBase, Material matEnergy, Material matHp)
        {
            var root = new GameObject("DefenseWall");
            CreatePrimitiveChild(root.transform, "Base", PrimitiveType.Cube,
                new Vector3(0, 0.012f, 0), new Vector3(0.13f, 0.024f, 0.045f), matBase, false);
            var shield = CreatePrimitiveChild(root.transform, "EnergyBarrier", PrimitiveType.Cube,
                new Vector3(0, 0.048f, 0), new Vector3(0.115f, 0.055f, 0.022f), matEnergy, false);

            // Removed primitive HealthBar on DefenseWall; shield barrier tints cyan -> amber -> crimson with damage
            Transform hpFill = null;

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.04f, 0);
            col.size = new Vector3(0.13f, 0.08f, 0.05f);

            var wall = root.AddComponent<DefenseWall>();
            var so = new SerializedObject(wall);
            so.FindProperty("wallRenderer").objectReferenceValue = shield.GetComponent<Renderer>();
            so.FindProperty("healthBarFill").objectReferenceValue = hpFill;
            so.ApplyModifiedPropertiesWithoutUndo();

            return SaveAndDestroy(root, "DefenseWall");
        }

        static GameObject BuildProjectilePrefab(string name, Material matProj, bool isRocket)
        {
            var root = new GameObject(name);
            if (isRocket)
            {
                var body = CreatePrimitiveChild(root.transform, "Visual", PrimitiveType.Capsule,
                    Vector3.zero, new Vector3(0.018f, 0.028f, 0.018f), matProj, false);
                body.transform.localRotation = Quaternion.Euler(90f, 0, 0);
                root.AddComponent<RocketProjectile>();
            }
            else
            {
                CreatePrimitiveChild(root.transform, "Visual", PrimitiveType.Sphere,
                    Vector3.zero, Vector3.one * 0.022f, matProj, false);
                root.AddComponent<TurretProjectile>();
            }
            return SaveAndDestroy(root, name);
        }

        static GameObject BuildCannonPrefab(Material matBase, Material matAccent, GameObject projPrefab, ref int attached)
        {
            var root = new GameObject("CannonTurret");
            var head = new GameObject("TurretHead");
            head.transform.SetParent(root.transform, false);

            GameObject model = TryAttachNormalizedModel(head.transform, "CannonTurretModel.glb", 0.11f, ref attached);
            if (model == null)
            {
                CreatePrimitiveChild(root.transform, "Base", PrimitiveType.Cylinder,
                    new Vector3(0, 0.018f, 0), new Vector3(0.085f, 0.018f, 0.085f), matBase, false);
                head.transform.localPosition = new Vector3(0, 0.052f, 0);
                CreatePrimitiveChild(head.transform, "Body", PrimitiveType.Cube,
                    Vector3.zero, new Vector3(0.055f, 0.042f, 0.065f), matAccent, false);
                var barrel = CreatePrimitiveChild(head.transform, "Barrel", PrimitiveType.Cylinder,
                    new Vector3(0, 0.005f, 0.048f), new Vector3(0.018f, 0.035f, 0.018f), matBase, false);
                barrel.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            }

            var firePoint = new GameObject("FirePoint");
            firePoint.transform.SetParent(head.transform, false);
            firePoint.transform.localPosition = model != null ? new Vector3(0, 0.07f, 0.055f) : new Vector3(0, 0.005f, 0.088f);

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.055f, 0);
            col.size = new Vector3(0.10f, 0.11f, 0.10f);

            var turret = root.AddComponent<CannonTurret>();
            var so = new SerializedObject(turret);
            so.FindProperty("turretHead").objectReferenceValue = head.transform;
            so.FindProperty("firePoint").objectReferenceValue = firePoint.transform;
            so.FindProperty("projectilePrefab").objectReferenceValue = projPrefab.GetComponent<TurretProjectile>();
            so.ApplyModifiedPropertiesWithoutUndo();

            return SaveAndDestroy(root, "CannonTurret");
        }

        static GameObject BuildLaserPrefab(Material matBase, Material matLaser, ref int attached)
        {
            var root = new GameObject("LaserTower");
            var head = new GameObject("EmitterHead");
            head.transform.SetParent(root.transform, false);

            GameObject model = TryAttachNormalizedModel(root.transform, "LaserTowerModel.glb", 0.145f, ref attached);
            if (model != null)
            {
                head.transform.localPosition = new Vector3(0, 0.13f, 0);
            }
            else
            {
                CreatePrimitiveChild(root.transform, "Base", PrimitiveType.Cylinder,
                    new Vector3(0, 0.02f, 0), new Vector3(0.08f, 0.02f, 0.08f), matBase, false);
                CreatePrimitiveChild(root.transform, "Spire", PrimitiveType.Cylinder,
                    new Vector3(0, 0.065f, 0), new Vector3(0.032f, 0.05f, 0.032f), matBase, false);
                head.transform.localPosition = new Vector3(0, 0.115f, 0);
                CreatePrimitiveChild(head.transform, "Crystal", PrimitiveType.Sphere,
                    Vector3.zero, Vector3.one * 0.04f, matLaser, false);
            }

            var lr = root.AddComponent<LineRenderer>();
            lr.sharedMaterial = matLaser;
            lr.startWidth = 0.009f;
            lr.endWidth = 0.005f;
            lr.useWorldSpace = true;
            lr.enabled = false;

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.07f, 0);
            col.size = new Vector3(0.09f, 0.14f, 0.09f);

            var tower = root.AddComponent<LaserTower>();
            var so = new SerializedObject(tower);
            so.FindProperty("turretHead").objectReferenceValue = head.transform;
            so.FindProperty("firePoint").objectReferenceValue = head.transform;
            so.FindProperty("beamLine").objectReferenceValue = lr;
            so.ApplyModifiedPropertiesWithoutUndo();

            return SaveAndDestroy(root, "LaserTower");
        }

        static GameObject BuildCryoPrefab(Material matBase, Material matCryo, Material matPulse, ref int attached)
        {
            var root = new GameObject("CryoTower");
            GameObject model = TryAttachNormalizedModel(root.transform, "CryoTowerModel.glb", 0.125f, ref attached);
            if (model == null)
            {
                CreatePrimitiveChild(root.transform, "Base", PrimitiveType.Cylinder,
                    new Vector3(0, 0.02f, 0), new Vector3(0.085f, 0.02f, 0.085f), matBase, false);
                CreatePrimitiveChild(root.transform, "CryoCore", PrimitiveType.Cylinder,
                    new Vector3(0, 0.065f, 0), new Vector3(0.048f, 0.045f, 0.048f), matCryo, false);
            }

            var pulseRing = CreatePrimitiveChild(root.transform, "PulseRing", PrimitiveType.Cylinder,
                new Vector3(0, 0.01f, 0), new Vector3(0.1f, 0.004f, 0.1f), matPulse, false);
            pulseRing.SetActive(false);

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.06f, 0);
            col.size = new Vector3(0.095f, 0.12f, 0.095f);

            var cryo = root.AddComponent<CryoTower>();
            var so = new SerializedObject(cryo);
            so.FindProperty("pulseRingVisual").objectReferenceValue = pulseRing.transform;
            so.ApplyModifiedPropertiesWithoutUndo();

            return SaveAndDestroy(root, "CryoTower");
        }

        static GameObject BuildRocketPrefab(Material matBase, Material matAccent, GameObject rocketProjPrefab, ref int attached)
        {
            var root = new GameObject("RocketLauncher");
            var head = new GameObject("TurretHead");
            head.transform.SetParent(root.transform, false);

            GameObject model = TryAttachNormalizedModel(head.transform, "RocketLauncherModel.glb", 0.12f, ref attached);
            if (model == null)
            {
                CreatePrimitiveChild(root.transform, "Base", PrimitiveType.Cylinder,
                    new Vector3(0, 0.02f, 0), new Vector3(0.09f, 0.02f, 0.09f), matBase, false);
                head.transform.localPosition = new Vector3(0, 0.06f, 0);
                CreatePrimitiveChild(head.transform, "Pod", PrimitiveType.Cube,
                    Vector3.zero, new Vector3(0.07f, 0.055f, 0.075f), matAccent, false);
            }

            var firePoint = new GameObject("FirePoint");
            firePoint.transform.SetParent(head.transform, false);
            firePoint.transform.localPosition = new Vector3(0, 0.085f, 0.045f);

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.06f, 0);
            col.size = new Vector3(0.10f, 0.12f, 0.10f);

            var turret = root.AddComponent<RocketTurret>();
            var so = new SerializedObject(turret);
            so.FindProperty("turretHead").objectReferenceValue = head.transform;
            so.FindProperty("firePoint").objectReferenceValue = firePoint.transform;
            so.FindProperty("rocketPrefab").objectReferenceValue = rocketProjPrefab.GetComponent<RocketProjectile>();
            so.ApplyModifiedPropertiesWithoutUndo();

            return SaveAndDestroy(root, "RocketLauncher");
        }

        static GameObject BuildSpaceMarinePrefab(Material matMarine, GameObject boltPrefab, ref int attached)
        {
            var root = new GameObject("SpaceMarine");
            var body = new GameObject("Visuals");
            body.transform.SetParent(root.transform, false);

            GameObject model = TryAttachNormalizedModel(body.transform, "SpaceMarineModel.glb", 0.105f, ref attached);
            if (model == null)
            {
                CreatePrimitiveChild(body.transform, "MarineBody", PrimitiveType.Capsule,
                    new Vector3(0, 0.05f, 0), new Vector3(0.045f, 0.05f, 0.045f), matMarine, false);
            }
            else
            {
                AttachGLBAnimations(root, model, "SpaceMarineModel.glb", defaultToAttack: true);
            }

            var firePoint = new GameObject("FirePoint");
            firePoint.transform.SetParent(body.transform, false);
            firePoint.transform.localPosition = new Vector3(0.02f, 0.065f, 0.04f);

            var col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0, 0.052f, 0);
            col.radius = 0.035f;
            col.height = 0.105f;

            var marine = root.AddComponent<SpaceMarineDefender>();
            var so = new SerializedObject(marine);
            so.FindProperty("turretHead").objectReferenceValue = body.transform;
            so.FindProperty("firePoint").objectReferenceValue = firePoint.transform;
            so.FindProperty("boltPrefab").objectReferenceValue = boltPrefab.GetComponent<TurretProjectile>();
            so.ApplyModifiedPropertiesWithoutUndo();

            return SaveAndDestroy(root, "SpaceMarine");
        }

        static GameObject BuildSpaceEngineerPrefab(Material matBeam, ref int attached)
        {
            var root = new GameObject("SpaceEngineer");
            var body = new GameObject("Visuals");
            body.transform.SetParent(root.transform, false);

            GameObject model = TryAttachNormalizedModel(body.transform, "SpaceEngineerModel.glb", 0.105f, ref attached);
            if (model == null)
            {
                CreatePrimitiveChild(body.transform, "EngBody", PrimitiveType.Capsule,
                    new Vector3(0, 0.05f, 0), new Vector3(0.045f, 0.05f, 0.045f), matBeam, false);
            }
            else
            {
                AttachGLBAnimations(root, model, "SpaceEngineerModel.glb", defaultToAttack: true);
            }

            var emitter = new GameObject("RepairEmitter");
            emitter.transform.SetParent(body.transform, false);
            emitter.transform.localPosition = new Vector3(0.02f, 0.06f, 0.035f);

            var lr = root.AddComponent<LineRenderer>();
            lr.sharedMaterial = matBeam;
            lr.startWidth = 0.008f;
            lr.endWidth = 0.006f;
            lr.useWorldSpace = true;
            lr.enabled = false;

            var col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0, 0.052f, 0);
            col.radius = 0.035f;
            col.height = 0.105f;

            var eng = root.AddComponent<BaseEngineerDefender>();
            var so = new SerializedObject(eng);
            so.FindProperty("visualsRoot").objectReferenceValue = body.transform;
            so.FindProperty("emitterPoint").objectReferenceValue = emitter.transform;
            so.FindProperty("repairBeam").objectReferenceValue = lr;
            so.ApplyModifiedPropertiesWithoutUndo();

            return SaveAndDestroy(root, "SpaceEngineer");
        }

        static GameObject BuildSniperPrefab(Material matTracer, ref int attached)
        {
            var root = new GameObject("SniperTrooper");
            var body = new GameObject("Visuals");
            body.transform.SetParent(root.transform, false);

            GameObject model = TryAttachNormalizedModel(body.transform, "SniperTrooperModel.glb", 0.108f, ref attached);
            if (model == null)
            {
                CreatePrimitiveChild(body.transform, "SniperBody", PrimitiveType.Capsule,
                    new Vector3(0, 0.05f, 0), new Vector3(0.042f, 0.052f, 0.042f), matTracer, false);
            }
            else
            {
                AttachGLBAnimations(root, model, "SniperTrooperModel.glb", defaultToAttack: true);
            }

            var firePoint = new GameObject("FirePoint");
            firePoint.transform.SetParent(body.transform, false);
            firePoint.transform.localPosition = new Vector3(0.015f, 0.07f, 0.055f);

            var lr = root.AddComponent<LineRenderer>();
            lr.sharedMaterial = matTracer;
            lr.startWidth = 0.006f;
            lr.endWidth = 0.003f;
            lr.useWorldSpace = true;
            lr.enabled = false;

            var col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0, 0.054f, 0);
            col.radius = 0.035f;
            col.height = 0.108f;

            var sniper = root.AddComponent<SniperDefender>();
            var so = new SerializedObject(sniper);
            so.FindProperty("turretHead").objectReferenceValue = body.transform;
            so.FindProperty("firePoint").objectReferenceValue = firePoint.transform;
            so.FindProperty("tracerLine").objectReferenceValue = lr;
            so.ApplyModifiedPropertiesWithoutUndo();

            return SaveAndDestroy(root, "SniperTrooper");
        }

        static GameObject BuildGroundAlienPrefab(
            string prefabName, string modelFileName, EnemyKind kind, float targetHeight, float hp, float speed, float dmg,
            int energyReward, int scoreReward, float kbResist,
            Material matBody, Material matEye, Material matHp, ref int attached)
        {
            var root = new GameObject(prefabName);
            var visuals = new GameObject("Visuals");
            visuals.transform.SetParent(root.transform, false);

            Renderer mainRenderer = null;
            GameObject model = TryAttachNormalizedModel(visuals.transform, modelFileName, targetHeight, ref attached);
            if (model != null)
            {
                mainRenderer = model.GetComponentInChildren<Renderer>();
                AttachGLBAnimations(root, model, modelFileName, defaultToAttack: false);
            }
            else
            {
                float scale = targetHeight / 0.075f;
                var body = CreatePrimitiveChild(visuals.transform, "Body", PrimitiveType.Capsule,
                    new Vector3(0, 0.035f * scale, 0), new Vector3(0.038f, 0.035f, 0.038f) * scale, matBody, false);
                CreatePrimitiveChild(visuals.transform, "EyeLeft", PrimitiveType.Sphere,
                    new Vector3(-0.009f, 0.052f, 0.017f) * scale, Vector3.one * 0.01f * scale, matEye, false);
                CreatePrimitiveChild(visuals.transform, "EyeRight", PrimitiveType.Sphere,
                    new Vector3(0.009f, 0.052f, 0.017f) * scale, Vector3.one * 0.01f * scale, matEye, false);
                mainRenderer = body.GetComponent<Renderer>();
            }

            // Enemy HP bars removed per playtest feedback for cleaner MR visuals
            Transform hpFill = null;

            var col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0, targetHeight * 0.5f, 0);
            col.radius = Mathf.Clamp(targetHeight * 0.38f, 0.028f, 0.075f);
            col.height = targetHeight;

            var alien = root.AddComponent<GroundAlien>();
            var so = new SerializedObject(alien);
            so.FindProperty("enemyKind").enumValueIndex = (int)kind;
            so.FindProperty("maxHealth").floatValue = hp;
            so.FindProperty("moveSpeed").floatValue = speed;
            so.FindProperty("attackDamage").floatValue = dmg;
            so.FindProperty("energyReward").intValue = energyReward;
            so.FindProperty("scoreReward").intValue = scoreReward;
            so.FindProperty("knockbackResistance").floatValue = kbResist;
            so.FindProperty("bodyRenderer").objectReferenceValue = mainRenderer;
            so.FindProperty("healthBarFill").objectReferenceValue = hpFill;
            so.FindProperty("visualsRoot").objectReferenceValue = visuals.transform;
            so.ApplyModifiedPropertiesWithoutUndo();

            return SaveAndDestroy(root, prefabName);
        }

        static GameObject BuildFlyingSaucerPrefab(
            string prefabName, string modelFileName, EnemyKind kind, float targetHeight,
            float hp, float speed, float dmg, int energyReward, int scoreReward,
            Material matHull, Material matDome, Material matHp, ref int attached)
        {
            var root = new GameObject(prefabName);
            var disk = new GameObject("SaucerDisk");
            disk.transform.SetParent(root.transform, false);

            Renderer mainRenderer = null;
            GameObject model = TryAttachNormalizedModel(disk.transform, modelFileName, targetHeight, ref attached);
            if (model != null)
            {
                // Center vertically around origin so saucer spins cleanly in mid-air
                model.transform.localPosition -= new Vector3(0f, targetHeight * 0.5f, 0f);
                mainRenderer = model.GetComponentInChildren<Renderer>();
            }
            else
            {
                var hull = CreatePrimitiveChild(disk.transform, "Hull", PrimitiveType.Cylinder,
                    Vector3.zero, new Vector3(0.14f, 0.016f, 0.14f), matHull, false);
                CreatePrimitiveChild(disk.transform, "Dome", PrimitiveType.Sphere,
                    new Vector3(0, 0.018f, 0), new Vector3(0.072f, 0.045f, 0.072f), matDome, false);
                mainRenderer = hull.GetComponent<Renderer>();
            }

            // Enemy HP bars removed per playtest feedback for cleaner MR visuals
            Transform hpFill = null;

            var col = root.AddComponent<SphereCollider>();
            col.radius = Mathf.Clamp(targetHeight * 0.68f, 0.065f, 0.095f);

            var rb = root.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.isKinematic = true;

            var saucer = root.AddComponent<FlyingSaucer>();
            var so = new SerializedObject(saucer);
            so.FindProperty("enemyKind").enumValueIndex = (int)kind;
            so.FindProperty("maxHealth").floatValue = hp;
            so.FindProperty("moveSpeed").floatValue = speed;
            so.FindProperty("attackDamage").floatValue = dmg;
            so.FindProperty("energyReward").intValue = energyReward;
            so.FindProperty("scoreReward").intValue = scoreReward;
            so.FindProperty("bodyRenderer").objectReferenceValue = mainRenderer;
            so.FindProperty("healthBarFill").objectReferenceValue = hpFill;
            so.FindProperty("saucerDisk").objectReferenceValue = disk.transform;
            so.ApplyModifiedPropertiesWithoutUndo();

            return SaveAndDestroy(root, prefabName);
        }

        static GameObject BuildPortalPrefab(string name, string modelFileName, PortalKind kind, Material matGlow, Material matRim, ref int attached)
        {
            var root = new GameObject(name);
            var ring = new GameObject("PortalVisual");
            ring.transform.SetParent(root.transform, false);

            Transform vortexTransform = null;

            if (kind == PortalKind.Surface)
            {
                GameObject model = TryAttachNormalizedModel(ring.transform, modelFileName, 0.036f, ref attached);
                if (model != null)
                {
                    AttachGLBAnimations(root, model, modelFileName, defaultToAttack: false);
                }
                else
                {
                    CreatePrimitiveChild(ring.transform, "Rim", PrimitiveType.Cylinder,
                        Vector3.zero, new Vector3(0.12f, 0.006f, 0.12f), matRim, false);
                    var vortex = CreatePrimitiveChild(ring.transform, "VortexCore", PrimitiveType.Cylinder,
                        new Vector3(0, 0.012f, 0), new Vector3(0.08f, 0.004f, 0.08f), matGlow, false);
                    vortexTransform = vortex.transform;
                }
            }
            else
            {
                GameObject model = TryAttachNormalizedModel(ring.transform, modelFileName, 0.40f, ref attached);
                if (model != null)
                {
                    // Center stargate vertically so it mounts flush on the wall center
                    model.transform.localPosition -= new Vector3(0f, 0.20f, 0f);
                    AttachGLBAnimations(root, model, modelFileName, defaultToAttack: false);
                }
                else
                {
                    var rim = CreatePrimitiveChild(ring.transform, "Rim", PrimitiveType.Cylinder,
                        Vector3.zero, new Vector3(0.34f, 0.015f, 0.34f), matRim, false);
                    rim.transform.localRotation = Quaternion.Euler(90f, 0, 0);
                    var vortex = CreatePrimitiveChild(ring.transform, "VortexCore", PrimitiveType.Cylinder,
                        new Vector3(0, 0, 0.01f), new Vector3(0.25f, 0.006f, 0.25f), matGlow, false);
                    vortex.transform.localRotation = Quaternion.Euler(90f, 0, 0);
                    vortexTransform = vortex.transform;
                }
            }

            var spawnPoint = new GameObject("SpawnPoint");
            spawnPoint.transform.SetParent(root.transform, false);
            spawnPoint.transform.localPosition = kind == PortalKind.Surface
                ? new Vector3(0, 0.025f, 0)
                : new Vector3(0, 0, 0.08f);

            var portal = root.AddComponent<AlienPortal>();
            var so = new SerializedObject(portal);
            so.FindProperty("portalKind").enumValueIndex = (int)kind;
            so.FindProperty("ringVisual").objectReferenceValue = ring.transform;
            so.FindProperty("vortexVisual").objectReferenceValue = vortexTransform;
            so.FindProperty("spawnPoint").objectReferenceValue = spawnPoint.transform;
            so.ApplyModifiedPropertiesWithoutUndo();

            return SaveAndDestroy(root, name);
        }

        static Transform CreateHealthBar(Transform parent, float yOffset, float width, Material matHp)
        {
            var holder = new GameObject("HealthBar");
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = new Vector3(0, yOffset, 0);

            var fill = CreatePrimitiveChild(holder.transform, "Fill", PrimitiveType.Cube,
                Vector3.zero, new Vector3(width, 0.01f, 0.01f), matHp, false);
            return fill.transform;
        }

        static GameObject CreatePrimitiveChild(Transform parent, string name, PrimitiveType type,
            Vector3 localPos, Vector3 localScale, Material mat, bool keepCollider)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        static GameObject SaveAndDestroy(GameObject go, string prefabName)
        {
            string path = $"{PrefabDir}/{prefabName}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        static void BuildScene(
            GameObject corePrefab, GameObject wallPrefab, GameObject cannonPrefab, GameObject laserPrefab,
            GameObject cryoPrefab, GameObject rocketPrefab, GameObject marinePrefab, GameObject engineerPrefab, GameObject sniperPrefab,
            GameObject runnerPrefab, GameObject invaderPrefab, GameObject tankPrefab, GameObject bossPrefab,
            GameObject saucerPrefab, GameObject armoredSaucerPrefab,
            GameObject surfacePortalPrefab, GameObject wallPortalPrefab,
            Material matGhostValid, Material matGhostInvalid, Material matTable)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = null;

            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.25f;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            var mrSetup = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/MRTemplateAssets/Prefabs/MR Interaction Setup.prefab");
            if (mrSetup != null)
            {
                PrefabUtility.InstantiatePrefab(mrSetup);
            }
            else
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                camGo.AddComponent<Camera>();
                camGo.transform.position = new Vector3(0, 1.45f, 0.35f);
                camGo.transform.rotation = Quaternion.Euler(35f, 0f, 0f);
            }

            var permsPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/MRTemplateAssets/Prefabs/Permissions Manager Variant.prefab");
            if (permsPrefab != null)
                PrefabUtility.InstantiatePrefab(permsPrefab);

            var table = GameObject.CreatePrimitive(PrimitiveType.Cube);
            table.name = "EditorTestTable (Auto-Hides on Quest 3)";
            table.transform.position = new Vector3(0f, 0.85f, 1.15f);
            table.transform.localScale = new Vector3(1.5f, 0.05f, 1.0f);
            table.GetComponent<Renderer>().sharedMaterial = matTable;
            table.AddComponent<EditorOnlyTable>();

            var gameRoot = new GameObject("CommandDeskGame");
            gameRoot.AddComponent<MRPassthroughBootstrap>();
            var gm = gameRoot.AddComponent<GameManager>();
            var pm = gameRoot.AddComponent<PortalManager>();
            var wm = gameRoot.AddComponent<WaveManager>();
            var placement = gameRoot.AddComponent<SurfacePlacementController>();
            var swatter = gameRoot.AddComponent<HandSwatter>();
            var soSwat = new SerializedObject(swatter);
            soSwat.FindProperty("comicBoomSprite").objectReferenceValue = LoadBuildingIcon("ComicBoom.png");
            soSwat.ApplyModifiedPropertiesWithoutUndo();
            var grabber = gameRoot.AddComponent<HandGrabController>();
            var soGrab = new SerializedObject(grabber);
            soGrab.FindProperty("placementController").objectReferenceValue = placement;
            soGrab.ApplyModifiedPropertiesWithoutUndo();

            var soPm = new SerializedObject(pm);
            soPm.FindProperty("surfacePortalPrefab").objectReferenceValue = surfacePortalPrefab.GetComponent<AlienPortal>();
            soPm.FindProperty("wallPortalPrefab").objectReferenceValue = wallPortalPrefab.GetComponent<AlienPortal>();
            soPm.ApplyModifiedPropertiesWithoutUndo();

            var soWm = new SerializedObject(wm);
            soWm.FindProperty("runnerPrefab").objectReferenceValue = runnerPrefab.GetComponent<EnemyBase>();
            soWm.FindProperty("invaderPrefab").objectReferenceValue = invaderPrefab.GetComponent<EnemyBase>();
            soWm.FindProperty("tankPrefab").objectReferenceValue = tankPrefab.GetComponent<EnemyBase>();
            soWm.FindProperty("bossPrefab").objectReferenceValue = bossPrefab.GetComponent<EnemyBase>();
            soWm.FindProperty("flyingSaucerPrefab").objectReferenceValue = saucerPrefab.GetComponent<EnemyBase>();
            soWm.FindProperty("armoredSaucerPrefab").objectReferenceValue = armoredSaucerPrefab.GetComponent<EnemyBase>();
            soWm.FindProperty("portalManager").objectReferenceValue = pm;
            soWm.ApplyModifiedPropertiesWithoutUndo();

            var soPlace = new SerializedObject(placement);
            soPlace.FindProperty("coreFlagPrefab").objectReferenceValue = corePrefab.GetComponent<CoreFlag>();
            soPlace.FindProperty("ghostValidMaterial").objectReferenceValue = matGhostValid;
            soPlace.FindProperty("ghostInvalidMaterial").objectReferenceValue = matGhostInvalid;

            var configsProp = soPlace.FindProperty("defenseConfigs");
            configsProp.arraySize = 8;
            SetDefenseConfig(configsProp.GetArrayElementAtIndex(0), PlacementItemType.DefenseWall, "Стена", 25, wallPrefab);
            SetDefenseConfig(configsProp.GetArrayElementAtIndex(1), PlacementItemType.SpaceMarine, "Солдат", 45, marinePrefab);
            SetDefenseConfig(configsProp.GetArrayElementAtIndex(2), PlacementItemType.CannonTurret, "Пушка", 65, cannonPrefab);
            SetDefenseConfig(configsProp.GetArrayElementAtIndex(3), PlacementItemType.SpaceEngineer, "Инженер", 85, engineerPrefab);
            SetDefenseConfig(configsProp.GetArrayElementAtIndex(4), PlacementItemType.CryoTower, "Крио-башня", 105, cryoPrefab);
            SetDefenseConfig(configsProp.GetArrayElementAtIndex(5), PlacementItemType.SniperTrooper, "Снайпер", 145, sniperPrefab);
            SetDefenseConfig(configsProp.GetArrayElementAtIndex(6), PlacementItemType.LaserTower, "Лазер", 165, laserPrefab);
            SetDefenseConfig(configsProp.GetArrayElementAtIndex(7), PlacementItemType.RocketLauncher, "Ракетница", 220, rocketPrefab);
            soPlace.ApplyModifiedPropertiesWithoutUndo();

            var soGm = new SerializedObject(gm);
            soGm.FindProperty("portalManager").objectReferenceValue = pm;
            soGm.FindProperty("waveManager").objectReferenceValue = wm;
            soGm.FindProperty("placementController").objectReferenceValue = placement;
            soGm.ApplyModifiedPropertiesWithoutUndo();

            BuildMainMenuCanvas();
            BuildTableSetupCanvas(placement);
            BuildDefenseMenuCanvas(placement);
            BuildPauseCanvas();
            BuildEndGameCanvas();

            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        static void SetDefenseConfig(SerializedProperty elem, PlacementItemType type, string name, int cost, GameObject prefab)
        {
            elem.FindPropertyRelative("itemType").enumValueIndex = (int)type;
            elem.FindPropertyRelative("displayName").stringValue = name;
            elem.FindPropertyRelative("cost").intValue = cost;
            elem.FindPropertyRelative("prefab").objectReferenceValue = prefab;
        }

        static GameObject CreateWorldCanvas(string name, Vector3 pos, Vector2 size)
        {
            var canvasGo = new GameObject(name);
            canvasGo.transform.position = pos;
            canvasGo.transform.localScale = Vector3.one * 0.001f;

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvasGo.GetComponent<RectTransform>().sizeDelta = size;
            canvasGo.AddComponent<CanvasScaler>();
            canvasGo.AddComponent<GraphicRaycaster>();
            canvasGo.AddComponent<TrackedDeviceGraphicRaycaster>();
            return canvasGo;
        }

        static Sprite GetOrCreateRoundedSprite(string fileName, int size, int radius, int borderWidth, Color fillTint, Color borderColor, bool addInnerGlow)
        {
            Directory.CreateDirectory(IconDir);
            string path = $"{IconDir}/{fileName}";

            if (!File.Exists(path))
            {
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                float r = radius;
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = Mathf.Max(r - x, 0f, x - (size - 1 - r));
                        float dy = Mathf.Max(r - y, 0f, y - (size - 1 - r));
                        float dist = Mathf.Sqrt(dx * dx + dy * dy);

                        if (dist > r)
                        {
                            tex.SetPixel(x, y, Color.clear);
                        }
                        else if (dist > r - borderWidth)
                        {
                            float aa = Mathf.Clamp01(r - dist);
                            // Subtle cyan-to-violet gradient along the neon rim
                            float t = (float)x / size;
                            Color rim = Color.Lerp(borderColor, new Color(borderColor.r * 1.4f, borderColor.g * 0.78f, 1f, borderColor.a), t * 0.5f);
                            rim.a *= aa;
                            tex.SetPixel(x, y, rim);
                        }
                        else
                        {
                            // Sleek top-light glass gradient + soft inner cyan edge glow
                            float vGrad = Mathf.Lerp(0.82f, 1.12f, (float)y / size);
                            Color c = new Color(
                                Mathf.Clamp01(fillTint.r * vGrad),
                                Mathf.Clamp01(fillTint.g * vGrad),
                                Mathf.Clamp01(fillTint.b * vGrad),
                                fillTint.a);

                            if (addInnerGlow && dist > r - borderWidth - 8f)
                            {
                                float glow = 1f - ((r - borderWidth) - dist) / 8f;
                                c = Color.Lerp(c, new Color(0.18f, 0.78f, 1f, fillTint.a), glow * 0.22f);
                            }

                            tex.SetPixel(x, y, c);
                        }
                    }
                }
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }

            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                bool changed = false;
                if (importer.textureType != TextureImporterType.Sprite)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    changed = true;
                }
                if (importer.spriteImportMode != SpriteImportMode.Single)
                {
                    importer.spriteImportMode = SpriteImportMode.Single;
                    changed = true;
                }
                Vector4 border = new Vector4(radius + 3, radius + 3, radius + 3, radius + 3);
                if (importer.spriteBorder != border)
                {
                    importer.spriteBorder = border;
                    changed = true;
                }
                if (changed) importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static void AttachGLBAnimations(GameObject root, GameObject modelRoot, string modelFileName, bool defaultToAttack = false)
        {
            string path = $"{ModelDir}/{modelFileName}";
            var allAssets = AssetDatabase.LoadAllAssetsAtPath(path);
            var clips = new System.Collections.Generic.List<AnimationClip>();
            if (allAssets != null)
            {
                foreach (var obj in allAssets)
                {
                    if (obj is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                        clips.Add(clip);
                }
            }

            // Ensure Animator exists directly on the GLB model root for PlayableGraph binding
            if (modelRoot != null && modelRoot.GetComponent<Animator>() == null)
            {
                var anim = modelRoot.AddComponent<Animator>();
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            var player = root.AddComponent<AutoPlayGLBAnimation>();
            var so = new SerializedObject(player);
            so.FindProperty("modelRoot").objectReferenceValue = modelRoot;
            so.FindProperty("defaultToAttackClip").boolValue = defaultToAttack;
            if (clips.Count > 0)
            {
                var prop = so.FindProperty("clips");
                prop.arraySize = clips.Count;
                for (int i = 0; i < clips.Count; i++)
                    prop.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static GameObject CreatePanel(Transform parent, string name, Color bgColor, int pad = 22, float spacing = 12f)
        {
            var panel = new GameObject(name);
            panel.transform.SetParent(parent, false);
            var pr = panel.AddComponent<RectTransform>();
            pr.anchorMin = Vector2.zero;
            pr.anchorMax = Vector2.one;
            pr.offsetMin = Vector2.zero;
            pr.offsetMax = Vector2.zero;
            var img = panel.AddComponent<Image>();
            img.color = bgColor;
            if (s_HoloPanelSprite != null)
            {
                img.sprite = s_HoloPanelSprite;
                img.type = Image.Type.Sliced;
            }

            var layout = panel.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(pad, pad, pad, pad);
            layout.spacing = spacing;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            return panel;
        }

        static void StyleButton(Button btn, Image img, Color baseColor)
        {
            img.color = baseColor;
            if (s_HoloButtonSprite != null)
            {
                img.sprite = s_HoloButtonSprite;
                img.type = Image.Type.Sliced;
            }

            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
            cb.pressedColor = new Color(0.8f, 0.95f, 1f, 1f);
            cb.selectedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            cb.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.65f);
            btn.colors = cb;
        }

        static void BuildTableSetupCanvas(SurfacePlacementController placement)
        {
            var canvasGo = CreateWorldCanvas("TableSetupCanvas", new Vector3(0, 1.38f, 0.88f), new Vector2(580f, 430f));
            var panel = CreatePanel(canvasGo.transform, "TableSetupPanel", Color.white, 26, 12f);

            CreateLabel(panel.transform, "Title", "ВЫБОР ИГРОВОГО СТОЛА", 30, FontStyles.Bold, new Color(0.35f, 0.96f, 1f), 40f);

            var div = new GameObject("Divider");
            div.transform.SetParent(panel.transform, false);
            div.AddComponent<RectTransform>().sizeDelta = new Vector2(0, 3f);
            div.AddComponent<Image>().color = new Color(0.25f, 0.88f, 1f, 0.55f);

            TMP_Text status = CreateLabel(panel.transform, "ScanStatus", "Сканирование поверхностей комнаты...", 17, FontStyles.Normal, new Color(0.85f, 0.95f, 1f), 74f);
            status.textWrappingMode = TextWrappingModes.Normal;

            Button btnConfirm = CreateSizedButton(panel.transform, "BtnConfirmSurface", "ВЫБРАТЬ ЭТОТ СТОЛ", new Color(0.08f, 0.74f, 0.42f, 0.96f), 64f);
            Button btnNext = CreateSizedButton(panel.transform, "BtnNextSurface", "ДРУГАЯ ПОВЕРХНОСТЬ", new Color(0.10f, 0.48f, 0.78f, 0.94f), 54f);
            Button btnManual = CreateSizedButton(panel.transform, "BtnManualPlace", "РАЗМЕСТИТЬ ВРУЧНУЮ", new Color(0.76f, 0.42f, 0.14f, 0.94f), 54f);
            Button btnBack = CreateSizedButton(panel.transform, "BtnBackToScan", "← К НАЙДЕННЫМ СТОЛАМ", new Color(0.16f, 0.45f, 0.72f, 0.94f), 54f);

            btnBack.gameObject.SetActive(false);
            panel.SetActive(false);

            var scanner = canvasGo.AddComponent<SurfaceScannerController>();
            var so = new SerializedObject(scanner);
            so.FindProperty("setupPanelRoot").objectReferenceValue = panel;
            so.FindProperty("scanStatusText").objectReferenceValue = status;
            so.FindProperty("confirmSurfaceButton").objectReferenceValue = btnConfirm;
            so.FindProperty("nextSurfaceButton").objectReferenceValue = btnNext;
            so.FindProperty("manualModeButton").objectReferenceValue = btnManual;
            so.FindProperty("backToScanButton").objectReferenceValue = btnBack;
            so.FindProperty("placementController").objectReferenceValue = placement;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void BuildMainMenuCanvas()
        {
            var canvasGo = CreateWorldCanvas("MainMenuCanvas", new Vector3(0, 1.38f, 0.85f), new Vector2(560f, 470f));

            var mainPanel = CreatePanel(canvasGo.transform, "MainPanel", Color.white, 28, 14f);
            CreateLabel(mainPanel.transform, "Title", "COMMAND DESK", 42, FontStyles.Bold, new Color(0.35f, 0.96f, 1f), 48f);
            CreateLabel(mainPanel.transform, "Sub", "MIXED REALITY DEFENSE", 15, FontStyles.Bold, new Color(0.65f, 0.84f, 0.98f), 20f);

            // Sleek neon divider line
            var div = new GameObject("Divider");
            div.transform.SetParent(mainPanel.transform, false);
            div.AddComponent<RectTransform>().sizeDelta = new Vector2(0, 3f);
            div.AddComponent<Image>().color = new Color(0.25f, 0.88f, 1f, 0.55f);

            Button btnPlay = CreateSizedButton(mainPanel.transform, "BtnPlay", "ИГРАТЬ", new Color(0.08f, 0.72f, 0.45f, 0.96f), 72f);
            Button btnQuit = CreateSizedButton(mainPanel.transform, "BtnQuit", "ВЫХОД", new Color(0.18f, 0.22f, 0.32f, 0.92f), 54f);

            // Compact How-To-Play glass card right on the Main Menu so every player knows all mechanics immediately!
            var guideCard = new GameObject("HowToPlayCard");
            guideCard.transform.SetParent(mainPanel.transform, false);
            var gImg = guideCard.AddComponent<Image>();
            gImg.color = Color.white;
            if (s_HoloBadgeSprite != null) { gImg.sprite = s_HoloBadgeSprite; gImg.type = Image.Type.Sliced; }
            guideCard.AddComponent<LayoutElement>().preferredHeight = 112f;
            var gTxtGo = new GameObject("GuideText");
            gTxtGo.transform.SetParent(guideCard.transform, false);
            var gr = gTxtGo.AddComponent<RectTransform>();
            gr.anchorMin = Vector2.zero; gr.anchorMax = Vector2.one;
            gr.offsetMin = new Vector2(14f, 8f); gr.offsetMax = new Vector2(-14f, -8f);
            var gTmp = gTxtGo.AddComponent<TextMeshProUGUI>();
            if (s_RussianFont != null) gTmp.font = s_RussianFont;
            gTmp.text =
                "• <b>Турели и солдаты</b> бьют наземных врагов на столе\n" +
                "• <b>Летающие тарелки (НЛО)</b> — <b>СБИВАЙ РУКАМИ</b> или хватай <b>Grip</b> и кидай!\n" +
                "• <b>Grip</b> — переставить постройку  |  <b>X / Y / B</b> — меню построек";
            gTmp.fontSize = 15;
            gTmp.color = new Color(0.84f, 0.95f, 1f);
            gTmp.alignment = TextAlignmentOptions.MidlineLeft;
            gTmp.textWrappingMode = TextWrappingModes.Normal;

            var ui = canvasGo.AddComponent<MainMenuUI>();
            var so = new SerializedObject(ui);
            so.FindProperty("mainPanel").objectReferenceValue = mainPanel;
            so.FindProperty("playButton").objectReferenceValue = btnPlay;
            so.FindProperty("quitButton").objectReferenceValue = btnQuit;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static Sprite LoadBuildingIcon(string fileName)
        {
            string path = $"{IconDir}/{fileName}";
            if (!File.Exists(path)) return null;

            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null && (importer.textureType != TextureImporterType.Sprite ||
                                     importer.spriteImportMode != SpriteImportMode.Single ||
                                     importer.maxTextureSize > 256))
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.maxTextureSize = 256;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static Button CreateIconCardButton(Transform parent, string name, string title, string priceLabel, string iconFileName, Color accentColor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var cardLe = go.AddComponent<LayoutElement>();
            cardLe.minWidth = 140f;
            cardLe.preferredWidth = 165f;
            cardLe.flexibleWidth = 1f;
            var bg = go.AddComponent<Image>();
            bg.color = Color.white;
            if (s_HoloCardSprite != null)
            {
                bg.sprite = s_HoloCardSprite;
                bg.type = Image.Type.Sliced;
            }
            var btn = go.AddComponent<Button>();
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.22f, 1.32f, 1.45f, 1f);
            cb.pressedColor = new Color(0.75f, 0.95f, 1.1f, 1f);
            cb.selectedColor = new Color(1.15f, 1.25f, 1.35f, 1f);
            btn.colors = cb;

            var vlg = go.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(8, 8, 6, 8);
            vlg.spacing = 4f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // Sleek neon accent bar along the top of the dark glass card
            var accentBar = new GameObject("AccentBar");
            accentBar.transform.SetParent(go.transform, false);
            accentBar.AddComponent<Image>().color = accentColor;
            accentBar.AddComponent<LayoutElement>().preferredHeight = 5f;

            Sprite sprite = !string.IsNullOrEmpty(iconFileName) ? LoadBuildingIcon(iconFileName) : null;
            if (sprite != null)
            {
                var imgGo = new GameObject("Icon");
                imgGo.transform.SetParent(go.transform, false);
                var img = imgGo.AddComponent<Image>();
                img.sprite = sprite;
                img.preserveAspect = true;
                var le = imgGo.AddComponent<LayoutElement>();
                le.preferredHeight = 76f;
                le.flexibleHeight = 1f;
            }

            var txtGo = new GameObject("Title");
            txtGo.transform.SetParent(go.transform, false);
            var tmp = txtGo.AddComponent<TextMeshProUGUI>();
            if (s_RussianFont != null) tmp.font = s_RussianFont;
            tmp.text = title;
            tmp.fontSize = 15;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = Color.white;
            tmp.alignment = TextAlignmentOptions.Center;
            txtGo.AddComponent<LayoutElement>().preferredHeight = sprite != null ? 22f : 68f;

            if (!string.IsNullOrEmpty(priceLabel))
            {
                var badge = new GameObject("PriceBadge");
                badge.transform.SetParent(go.transform, false);
                var badgeImg = badge.AddComponent<Image>();
                badgeImg.color = Color.white;
                if (s_HoloBadgeSprite != null)
                {
                    badgeImg.sprite = s_HoloBadgeSprite;
                    badgeImg.type = Image.Type.Sliced;
                }
                badge.AddComponent<LayoutElement>().preferredHeight = 22f;

                var pTxtGo = new GameObject("PriceText");
                pTxtGo.transform.SetParent(badge.transform, false);
                var pr = pTxtGo.AddComponent<RectTransform>();
                pr.anchorMin = Vector2.zero;
                pr.anchorMax = Vector2.one;
                pr.offsetMin = Vector2.zero;
                pr.offsetMax = Vector2.zero;
                var pTmp = pTxtGo.AddComponent<TextMeshProUGUI>();
                if (s_RussianFont != null) pTmp.font = s_RussianFont;
                pTmp.text = priceLabel;
                pTmp.fontSize = 13;
                pTmp.fontStyle = FontStyles.Bold;
                pTmp.color = accentColor;
                pTmp.alignment = TextAlignmentOptions.Center;
            }

            return btn;
        }

        static void BuildDefenseMenuCanvas(SurfacePlacementController placement)
        {
            var canvasGo = CreateWorldCanvas("DefenseMenuCanvas", new Vector3(0f, 1.25f, 0.6f), new Vector2(920f, 610f));
            var panel = CreatePanel(canvasGo.transform, "MenuPanel", Color.white, 22, 11f);

            CreateLabel(panel.transform, "Title", "ГОЛОГРАММА ПОСТРОЕК", 26, FontStyles.Bold, new Color(0.35f, 0.96f, 1f), 34f);

            // Glass stats pill bar
            var statsBar = new GameObject("StatsBar");
            statsBar.transform.SetParent(panel.transform, false);
            var sbImg = statsBar.AddComponent<Image>();
            sbImg.color = Color.white;
            if (s_HoloBadgeSprite != null) { sbImg.sprite = s_HoloBadgeSprite; sbImg.type = Image.Type.Sliced; }
            statsBar.GetComponent<RectTransform>().sizeDelta = new Vector2(0, 34f);
            var statsTextGo = new GameObject("StatsText");
            statsTextGo.transform.SetParent(statsBar.transform, false);
            var sr = statsTextGo.AddComponent<RectTransform>();
            sr.anchorMin = Vector2.zero; sr.anchorMax = Vector2.one; sr.offsetMin = Vector2.zero; sr.offsetMax = Vector2.zero;
            TMP_Text statsText = statsTextGo.AddComponent<TextMeshProUGUI>();
            if (s_RussianFont != null) statsText.font = s_RussianFont;
            statsText.text = "Волна: 0/10  |  Ресурсы: 150  |  Ядро: 0";
            statsText.fontSize = 18;
            statsText.fontStyle = FontStyles.Bold;
            statsText.color = Color.white;
            statsText.alignment = TextAlignmentOptions.Center;

            TMP_Text statusText = CreateLabel(panel.transform, "StatusText", "Выберите Ядро, расставьте защиту на стол и нажмите «ГОТОВО»", 16, FontStyles.Italic, new Color(0.75f, 0.92f, 1f), 22f);

            var row1 = CreateHorizontalRow(panel.transform, "DefenseRow1", 148f);
            Button btnCore = CreateIconCardButton(row1.transform, "BtnCore", "Ядро", "БАЗА", "Icon_CoreFlag.png", new Color(0.25f, 0.92f, 1f));
            Button btnWall = CreateIconCardButton(row1.transform, "BtnWall", "Стена", "25 • Щит", "Icon_DefenseWall.png", new Color(0.35f, 0.78f, 1f));
            Button btnMarine = CreateIconCardButton(row1.transform, "BtnMarine", "Солдат", "45 • Земля", "Icon_SpaceMarine.png", new Color(0.38f, 0.72f, 1f));
            Button btnCannon = CreateIconCardButton(row1.transform, "BtnCannon", "Пушка", "65 • Земля", "Icon_CannonTurret.png", new Color(1f, 0.68f, 0.22f));
            Button btnEngineer = CreateIconCardButton(row1.transform, "BtnEngineer", "Инженер", "85 • Ремонт", "Icon_SpaceEngineer.png", new Color(0.25f, 0.95f, 0.55f));

            var row2 = CreateHorizontalRow(panel.transform, "DefenseRow2", 148f);
            Button btnCryo = CreateIconCardButton(row2.transform, "BtnCryo", "Крио", "105 • Замедл.", "Icon_CryoTower.png", new Color(0.35f, 0.9f, 1f));
            Button btnSniper = CreateIconCardButton(row2.transform, "BtnSniper", "Снайпер", "145 • Дальн.", "Icon_SniperTrooper.png", new Color(0.72f, 0.55f, 1f));
            Button btnLaser = CreateIconCardButton(row2.transform, "BtnLaser", "Лазер", "165 • Луч", "Icon_LaserTower.png", new Color(1f, 0.3f, 0.45f));
            Button btnRocket = CreateIconCardButton(row2.transform, "BtnRocket", "Ракетница", "220 • Взрыв", "Icon_RocketLauncher.png", new Color(1f, 0.5f, 0.2f));
            Button btnCombat = CreateIconCardButton(row2.transform, "BtnCombat", "Отмена", "СБРОС ВЫБОРА", "Icon_Cancel.png", new Color(0.95f, 0.45f, 0.45f));

            var row3 = CreateHorizontalRow(panel.transform, "ActionRow", 62f);
            Button btnStart = CreateButton(row3.transform, "BtnReady", "ГОТОВО — ЗАПУСТИТЬ ВОЛНУ", new Color(0.08f, 0.74f, 0.42f, 0.96f));
            Button btnSell = CreateButton(row3.transform, "BtnSell", "Удалить (+возврат)", new Color(0.78f, 0.34f, 0.14f, 0.94f));
            Button btnRestart = CreateButton(row3.transform, "BtnRestart", "Сбросить всё", new Color(0.22f, 0.25f, 0.35f, 0.92f));

            CreateLabel(panel.transform, "ControlsHint", "Триггер — поставить / удалить  |  Grip — тарелка / перестановка  |  X/Y/B — меню  |  ≡ (Menu) — пауза", 14, FontStyles.Normal, new Color(0.68f, 0.85f, 0.96f), 22f);

            // Larger glowing wrist toggle button hovering over left hand whenever hologram is closed
            var wristRoot = new GameObject("WristTogglePill");
            wristRoot.transform.SetParent(canvasGo.transform, false);
            var wr = wristRoot.AddComponent<RectTransform>();
            wr.sizeDelta = new Vector2(320f, 88f);
            wr.anchoredPosition = Vector2.zero;
            Button btnWrist = CreateSizedButton(wristRoot.transform, "BtnOpenHolo", "ПОСТРОЙКИ", new Color(0.08f, 0.56f, 0.85f, 0.94f), 88f);
            var bwr = btnWrist.GetComponent<RectTransform>();
            bwr.anchorMin = Vector2.zero;
            bwr.anchorMax = Vector2.one;
            bwr.offsetMin = Vector2.zero;
            bwr.offsetMax = Vector2.zero;
            wristRoot.SetActive(false);

            var menuUI = canvasGo.AddComponent<DefenseMenuUI>();
            var soMenu = new SerializedObject(menuUI);
            soMenu.FindProperty("menuPanelRoot").objectReferenceValue = panel;
            soMenu.FindProperty("wristToggleRoot").objectReferenceValue = wristRoot;
            soMenu.FindProperty("wristToggleButton").objectReferenceValue = btnWrist;
            soMenu.FindProperty("statusText").objectReferenceValue = statusText;
            soMenu.FindProperty("statsText").objectReferenceValue = statsText;
            soMenu.FindProperty("coreFlagButton").objectReferenceValue = btnCore;
            soMenu.FindProperty("wallButton").objectReferenceValue = btnWall;
            soMenu.FindProperty("marineButton").objectReferenceValue = btnMarine;
            soMenu.FindProperty("cannonButton").objectReferenceValue = btnCannon;
            soMenu.FindProperty("engineerButton").objectReferenceValue = btnEngineer;
            soMenu.FindProperty("cryoButton").objectReferenceValue = btnCryo;
            soMenu.FindProperty("sniperButton").objectReferenceValue = btnSniper;
            soMenu.FindProperty("laserButton").objectReferenceValue = btnLaser;
            soMenu.FindProperty("rocketButton").objectReferenceValue = btnRocket;
            soMenu.FindProperty("combatModeButton").objectReferenceValue = btnCombat;
            soMenu.FindProperty("startWaveButton").objectReferenceValue = btnStart;
            soMenu.FindProperty("sellModeButton").objectReferenceValue = btnSell;
            soMenu.FindProperty("restartButton").objectReferenceValue = btnRestart;
            soMenu.FindProperty("placementController").objectReferenceValue = placement;
            soMenu.ApplyModifiedPropertiesWithoutUndo();
        }

        static void BuildPauseCanvas()
        {
            var canvasGo = CreateWorldCanvas("PauseCanvas", new Vector3(0, 1.38f, 0.85f), new Vector2(460f, 360f));
            var panel = CreatePanel(canvasGo.transform, "PausePanel", Color.white, 28, 14f);

            CreateLabel(panel.transform, "PauseTitle", "ПАУЗА", 40, FontStyles.Bold, new Color(0.35f, 0.96f, 1f), 48f);

            var div = new GameObject("Divider");
            div.transform.SetParent(panel.transform, false);
            div.AddComponent<RectTransform>().sizeDelta = new Vector2(0, 3f);
            div.AddComponent<Image>().color = new Color(0.25f, 0.88f, 1f, 0.55f);

            Button btnResume = CreateSizedButton(panel.transform, "BtnResume", "ПРОДОЛЖИТЬ", new Color(0.08f, 0.74f, 0.42f, 0.96f), 64f);
            Button btnRestart = CreateSizedButton(panel.transform, "BtnPauseRestart", "ЗАНОВО", new Color(0.14f, 0.48f, 0.78f, 0.94f), 54f);
            Button btnMenu = CreateSizedButton(panel.transform, "BtnPauseMenu", "В МЕНЮ", new Color(0.20f, 0.24f, 0.34f, 0.92f), 54f);

            panel.SetActive(false);

            var pm = canvasGo.AddComponent<PauseManager>();
            var so = new SerializedObject(pm);
            so.FindProperty("pausePanelRoot").objectReferenceValue = panel;
            so.FindProperty("resumeButton").objectReferenceValue = btnResume;
            so.FindProperty("restartButton").objectReferenceValue = btnRestart;
            so.FindProperty("mainMenuButton").objectReferenceValue = btnMenu;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void BuildEndGameCanvas()
        {
            var canvasGo = CreateWorldCanvas("EndGameCanvas", new Vector3(0, 1.38f, 0.8f), new Vector2(540f, 360f));
            var panel = CreatePanel(canvasGo.transform, "EndPanel", Color.white, 28, 14f);

            TMP_Text title = CreateLabel(panel.transform, "ResultTitle", "ИТОГИ ИГРЫ", 38, FontStyles.Bold, new Color(0.35f, 0.96f, 1f), 50f);
            var endDiv = new GameObject("Divider");
            endDiv.transform.SetParent(panel.transform, false);
            endDiv.AddComponent<RectTransform>().sizeDelta = new Vector2(0, 3f);
            endDiv.AddComponent<Image>().color = new Color(0.25f, 0.88f, 1f, 0.55f);
            TMP_Text summary = CreateLabel(panel.transform, "SummaryText", "Пройдено волн: 0/10\nУничтожено врагов: 0", 22, FontStyles.Normal, Color.white, 110f);

            var row = CreateHorizontalRow(panel.transform, "EndButtons", 64f);
            Button btnReplay = CreateButton(row.transform, "BtnReplay", "ЗАНОВО", new Color(0.15f, 0.65f, 0.25f));
            Button btnMenu = CreateButton(row.transform, "BtnToMenu", "В МЕНЮ", new Color(0.22f, 0.42f, 0.68f));

            panel.SetActive(false);

            var ui = canvasGo.AddComponent<EndGameUI>();
            var so = new SerializedObject(ui);
            so.FindProperty("endPanelRoot").objectReferenceValue = panel;
            so.FindProperty("resultTitleText").objectReferenceValue = title;
            so.FindProperty("summaryText").objectReferenceValue = summary;
            so.FindProperty("replayButton").objectReferenceValue = btnReplay;
            so.FindProperty("mainMenuButton").objectReferenceValue = btnMenu;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static GameObject CreateHorizontalRow(Transform parent, string name, float height)
        {
            var row = new GameObject(name);
            row.transform.SetParent(parent, false);
            row.AddComponent<RectTransform>().sizeDelta = new Vector2(0, height);
            var hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;
            return row;
        }

        static TMP_FontAsset GetOrCreateRussianFontAsset()
        {
            string fontAssetPath = $"{MatDir}/InterRussian_SDF.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(fontAssetPath);
            if (existing != null) return existing;

            var ttf = AssetDatabase.LoadAssetAtPath<Font>("Assets/MRTemplateAssets/Fonts/Inter/Inter-Regular.ttf");
            if (ttf == null) return null;

            var fontAsset = TMP_FontAsset.CreateFontAsset(ttf);
            if (fontAsset == null) return null;

            fontAsset.atlasPopulationMode = AtlasPopulationMode.Dynamic;
            fontAsset.isMultiAtlasTexturesEnabled = true;

            AssetDatabase.CreateAsset(fontAsset, fontAssetPath);
            if (fontAsset.atlasTexture != null)
            {
                fontAsset.atlasTexture.name = "InterRussian_SDF Atlas";
                AssetDatabase.AddObjectToAsset(fontAsset.atlasTexture, fontAsset);
            }
            if (fontAsset.material != null)
            {
                fontAsset.material.name = "InterRussian_SDF Material";
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            }

            AssetDatabase.SaveAssets();
            return fontAsset;
        }

        static TMP_Text CreateLabel(Transform parent, string name, string text, float fontSize, FontStyles style, Color color, float height)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>().sizeDelta = new Vector2(0, height);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            if (s_RussianFont != null) tmp.font = s_RussianFont;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            return tmp;
        }

        static Button CreateSizedButton(Transform parent, string name, string label, Color bgColor, float height)
        {
            var btn = CreateButton(parent, name, label, bgColor);
            btn.GetComponent<RectTransform>().sizeDelta = new Vector2(0, height);
            return btn;
        }

        static Button CreateButton(Transform parent, string name, string label, Color bgColor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            var btn = go.AddComponent<Button>();
            StyleButton(btn, img, bgColor);

            var txtGo = new GameObject("Text");
            txtGo.transform.SetParent(go.transform, false);
            var txtRect = txtGo.AddComponent<RectTransform>();
            txtRect.anchorMin = Vector2.zero;
            txtRect.anchorMax = Vector2.one;
            txtRect.offsetMin = new Vector2(6, 4);
            txtRect.offsetMax = new Vector2(-6, -4);

            var tmp = txtGo.AddComponent<TextMeshProUGUI>();
            if (s_RussianFont != null) tmp.font = s_RussianFont;
            tmp.text = label;
            tmp.fontSize = 17;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = Color.white;
            tmp.alignment = TextAlignmentOptions.Center;
            return btn;
        }
    }
}
#endif
