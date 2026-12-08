#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using ImmersiveK3;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ImmersiveK3.Editor
{
    public sealed class K3SceneSetupWizard : EditorWindow
    {
        private const string RootName = "ImmersiveK3_Additions";
        private const string ExtinguisherModelPath = "Assets/fire_extinguisher (1).glb";
        private const string FireVfxPath = "Assets/Vefects/Free Fire VFX URP/Particles/VFX_Fire_01_Medium_Smoke.prefab";
        private const string ExitSignPath = "Assets/fire_exit_sign.glb";
        private const string XROriginPath = "Assets/Samples/XR Interaction Toolkit/3.0.11/Starter Assets/Prefabs/XR Origin (XR Rig).prefab";

        private bool createInactiveXROrigin = true;
        private bool useExistingVfx = true;
        private bool createExitSign = true;
        private Vector2 scroll;

        [MenuItem("Tools/Immersive K3/Scene Setup Wizard", priority = 1)]
        public static void Open()
        {
            GetWindow<K3SceneSetupWizard>("Immersive K3 Setup");
        }

        [MenuItem("Tools/Immersive K3/Build Non-Destructive Scene Setup", priority = 2)]
        public static void BuildFromMenu()
        {
            GetWindow<K3SceneSetupWizard>("Immersive K3 Setup").BuildSetup();
        }

        private void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("IMMERSIVE K3 — LAB SAFE VR", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Wizard ini menambahkan objek game di bawah satu root baru. Objek room yang sudah ada tidak dipindahkan, dihapus, atau diubah. Jalankan saat scene laboratorium sedang terbuka.",
                MessageType.Info);

            createInactiveXROrigin = EditorGUILayout.ToggleLeft("Tambahkan XR Origin sebagai objek nonaktif (opsional untuk tes VR)", createInactiveXROrigin);
            useExistingVfx = EditorGUILayout.ToggleLeft("Gunakan prefab Fire VFX yang sudah ada", useExistingVfx);
            createExitSign = EditorGUILayout.ToggleLeft("Tambahkan tanda EXIT sebagai objek baru", createExitSign);

            EditorGUILayout.Space(8);
            if (GUILayout.Button("BUILD SETUP (TIDAK MENGUBAH ROOM)", GUILayout.Height(36)))
                BuildSetup();

            EditorGUILayout.Space(5);
            if (GUILayout.Button("Pilih Root Tambahan yang Sudah Ada"))
            {
                GameObject root = GameObject.Find(RootName);
                if (root != null)
                    Selection.activeGameObject = root;
                else
                    EditorUtility.DisplayDialog("Belum ada setup", "Jalankan Build Setup terlebih dahulu.", "OK");
            }

            EditorGUILayout.Space(8);
            EditorGUILayout.HelpBox(
                "Setelah build: periksa posisi 5 marker K3_ZoneAnchor_* di Scene View. Marker baru dapat digeser ke tengah meja tanpa mengubah mesh meja. Untuk tes MacBook gunakan WASD + mouse. Tombol: P mulai, E ambil/lepas APAR, Q tarik pin, klik kiri tahan untuk menyemprot, X evakuasi.",
                MessageType.Warning);
            EditorGUILayout.EndScrollView();
        }

        private void BuildSetup()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Tidak dapat membuat setup", "Hentikan Play Mode terlebih dahulu.", "OK");
                return;
            }

            if (GameObject.Find(RootName) != null)
            {
                EditorUtility.DisplayDialog("Setup sudah ada", "Root ImmersiveK3_Additions sudah ada. Hapus root tersebut jika ingin membangun ulang. Room asli tidak disentuh.", "OK");
                return;
            }

            Bounds roomBounds = GetSceneBounds(out bool foundBounds);
            float floorY = foundBounds ? roomBounds.min.y : 0f;
            Vector3 spawnPosition = foundBounds
                ? new Vector3(roomBounds.center.x, floorY, roomBounds.min.z + Mathf.Max(1.5f, roomBounds.size.z * 0.12f))
                : new Vector3(0f, 0f, -3f);
            Vector3 stationPosition = foundBounds
                ? new Vector3(roomBounds.center.x, floorY, roomBounds.max.z - Mathf.Max(1.6f, roomBounds.size.z * 0.12f))
                : new Vector3(0f, 0f, 4f);

            GameObject root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Create Immersive K3 setup");
            root.transform.position = Vector3.zero;

            GameObject zonesRoot = new GameObject("01_Fire_Zones_and_Anchors");
            zonesRoot.transform.SetParent(root.transform, false);

            List<SurfaceCandidate> candidates = FindSurfaceCandidates();
            List<SurfaceCandidate> selectedSurfaces = ChooseFiveSurfaces(candidates);
            K3FireClass[] fireClasses = { K3FireClass.A, K3FireClass.B, K3FireClass.C, K3FireClass.D, K3FireClass.K };
            string[] labels = { "Zona A — Benda Padat", "Zona B — Cairan", "Zona C — Listrik", "Zona D — Logam", "Zona K — Minyak Masak" };
            var zones = new List<K3FireZone>();

            for (int i = 0; i < fireClasses.Length; i++)
            {
                Vector3 anchorPosition;
                Quaternion anchorRotation = Quaternion.identity;
                if (i < selectedSurfaces.Count)
                {
                    anchorPosition = selectedSurfaces[i].topCenter;
                    anchorRotation = selectedSurfaces[i].rotation;
                }
                else
                {
                    float angle = i * Mathf.PI * 2f / 5f;
                    Vector3 center = foundBounds ? roomBounds.center : Vector3.zero;
                    float radius = foundBounds ? Mathf.Min(roomBounds.extents.x, roomBounds.extents.z) * 0.55f : 3f;
                    anchorPosition = center + new Vector3(Mathf.Cos(angle) * radius, floorY + 0.95f, Mathf.Sin(angle) * radius);
                }

                GameObject zoneRoot = new GameObject("K3_ZoneAnchor_" + fireClasses[i]);
                zoneRoot.transform.SetParent(zonesRoot.transform, true);
                zoneRoot.transform.position = anchorPosition;
                zoneRoot.transform.rotation = anchorRotation;

                K3FireZone zone = zoneRoot.AddComponent<K3FireZone>();
                zone.fireClass = fireClasses[i];
                zone.zoneLabel = labels[i];
                zone.startingFireLevel = 10f;
                zone.extinguishRate = 1.8f;

                SphereCollider target = zoneRoot.AddComponent<SphereCollider>();
                target.isTrigger = true;
                target.radius = 0.65f;
                zone.SetTargetCollider(target);

                BuildHazardProp(zoneRoot.transform, fireClasses[i]);
                GameObject fireVisual = BuildFireVisual(zoneRoot.transform, useExistingVfx);
                zone.SetFireVisual(fireVisual);
                zones.Add(zone);
            }

            GameObject stationRoot = BuildExtinguisherStation(root.transform, stationPosition);
            List<K3Extinguisher> extinguishers = stationRoot.GetComponentsInChildren<K3Extinguisher>(true).ToList();

            GameObject playerRoot = BuildDesktopRig(root.transform, spawnPosition);
            Camera desktopCamera = playerRoot.GetComponentInChildren<Camera>();
            K3HUD desktopHud = BuildHud(desktopCamera.transform, "K3_HUD_Desktop");

            var huds = new List<K3HUD> { desktopHud };
            if (createInactiveXROrigin)
            {
                GameObject xrPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(XROriginPath);
                if (xrPrefab != null)
                {
                    GameObject xrRig = (GameObject)PrefabUtility.InstantiatePrefab(xrPrefab);
                    xrRig.name = "XR Origin (nonaktif — aktifkan saat tes VR)";
                    xrRig.transform.SetParent(root.transform, true);
                    xrRig.transform.position = spawnPosition;
                    xrRig.SetActive(false);
                    Camera xrCamera = xrRig.GetComponentInChildren<Camera>(true);
                    if (xrCamera != null)
                    {
                        K3HUD xrHud = BuildHud(xrCamera.transform, "K3_HUD_VR");
                        huds.Add(xrHud);
                    }
                }
                else
                {
                    Debug.LogWarning("Prefab XR Origin dari XR Interaction Toolkit sample tidak ditemukan. Desktop rig tetap dibuat.");
                }
            }

            if (createExitSign)
                BuildExitSign(root.transform, spawnPosition);

            if (FindFirstObjectByType<EventSystem>() == null)
            {
                GameObject eventSystemObject = new GameObject("K3_EventSystem");
                eventSystemObject.transform.SetParent(root.transform, false);
                eventSystemObject.AddComponent<EventSystem>();
                Type inputModuleType = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
                if (inputModuleType != null)
                    eventSystemObject.AddComponent(inputModuleType);
                else
                    eventSystemObject.AddComponent<StandaloneInputModule>();
            }

            if (FindFirstObjectByType<XRInteractionManager>() == null)
            {
                GameObject interactionManager = new GameObject("K3_XR_Interaction_Manager");
                interactionManager.transform.SetParent(root.transform, false);
                interactionManager.AddComponent<XRInteractionManager>();
            }

            K3GameManager manager = root.AddComponent<K3GameManager>();
            manager.Configure(zones.ToArray(), extinguishers.ToArray(), huds.ToArray());
            EditorUtility.SetDirty(manager);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeGameObject = root;
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorUtility.DisplayDialog(
                "Immersive K3 setup selesai",
                "Objek tambahan berhasil dibuat. Room asli tidak diubah. Periksa marker K3_ZoneAnchor_A sampai K di Scene View, lalu geser bila perlu agar tepat di atas meja. Simpan scene setelah memeriksa hasilnya.",
                "OK");
        }

        private static GameObject BuildExtinguisherStation(Transform parent, Vector3 position)
        {
            GameObject station = new GameObject("02_APAR_Station_5_Types");
            station.transform.SetParent(parent, false);
            station.transform.position = position;

            Material dark = MakeMaterial(new Color(0.10f, 0.13f, 0.16f));
            Material metal = MakeMaterial(new Color(0.40f, 0.45f, 0.49f));
            GameObject board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "APAR Station Backboard";
            board.transform.SetParent(station.transform, false);
            board.transform.localPosition = new Vector3(0f, 1.05f, 0.2f);
            board.transform.localScale = new Vector3(2.65f, 1.95f, 0.12f);
            board.GetComponent<Renderer>().sharedMaterial = dark;
            UnityEngine.Object.DestroyImmediate(board.GetComponent<Collider>());

            GameObject shelf = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shelf.name = "APAR Station Base Shelf";
            shelf.transform.SetParent(station.transform, false);
            shelf.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            shelf.transform.localScale = new Vector3(2.8f, 0.12f, 0.48f);
            shelf.GetComponent<Renderer>().sharedMaterial = metal;
            UnityEngine.Object.DestroyImmediate(shelf.GetComponent<Collider>());

            GameObject title = new GameObject("Station Title");
            title.transform.SetParent(station.transform, false);
            title.transform.localPosition = new Vector3(0f, 1.85f, -0.02f);
            CreateTextMesh(title.transform, "APAR STATION", 0.09f, Color.white, TextAnchor.MiddleCenter);

            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ExtinguisherModelPath);
            K3ExtinguishingAgent[] agents =
            {
                K3ExtinguishingAgent.Water,
                K3ExtinguishingAgent.Foam,
                K3ExtinguishingAgent.CarbonDioxide,
                K3ExtinguishingAgent.SpecialDryPowder,
                K3ExtinguishingAgent.WetChemical
            };
            string[] names = { "APAR AIR — A", "APAR FOAM — B", "APAR CO₂ — C", "APAR POWDER KHUSUS — D", "APAR WET CHEMICAL — K" };
            Color[] colors =
            {
                new Color(0.13f, 0.42f, 0.86f),
                new Color(0.12f, 0.58f, 0.35f),
                new Color(0.90f, 0.68f, 0.13f),
                new Color(0.48f, 0.27f, 0.72f),
                new Color(0.82f, 0.25f, 0.19f)
            };

            for (int i = 0; i < agents.Length; i++)
            {
                GameObject extinguisherRoot = new GameObject("K3_APAR_" + agents[i]);
                extinguisherRoot.transform.SetParent(station.transform, false);
                extinguisherRoot.transform.localPosition = new Vector3(-0.98f + i * 0.49f, 0.19f, -0.10f);
                extinguisherRoot.transform.localRotation = Quaternion.identity;

                if (model != null)
                {
                    GameObject modelInstance = (GameObject)PrefabUtility.InstantiatePrefab(model);
                    modelInstance.name = "APAR Model";
                    modelInstance.transform.SetParent(extinguisherRoot.transform, false);
                    modelInstance.transform.localPosition = Vector3.zero;
                    modelInstance.transform.localRotation = Quaternion.identity;
                    modelInstance.transform.localScale = Vector3.one;
                    RemoveChildColliders(modelInstance);
                }
                else
                {
                    BuildFallbackExtinguisherModel(extinguisherRoot.transform);
                }

                CapsuleCollider capsule = extinguisherRoot.AddComponent<CapsuleCollider>();
                capsule.direction = 1;
                capsule.center = new Vector3(0f, 0.22f, 0f);
                capsule.radius = 0.12f;
                capsule.height = 0.48f;

                Rigidbody body = extinguisherRoot.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                body.mass = 2.5f;

                K3Extinguisher extinguisher = extinguisherRoot.AddComponent<K3Extinguisher>();
                extinguisher.agent = agents[i];
                extinguisher.displayName = names[i];
                extinguisher.effectiveRange = 5f;
                extinguisher.extinguishRate = 1.8f;

                GameObject nozzle = new GameObject("Nozzle Aim Point");
                nozzle.transform.SetParent(extinguisherRoot.transform, false);
                nozzle.transform.localPosition = new Vector3(0f, 0.32f, 0.14f);
                nozzle.transform.localRotation = Quaternion.identity;
                extinguisher.nozzle = nozzle.transform;

                ParticleSystem spray = CreateSprayEffect(nozzle.transform);
                extinguisher.sprayEffect = spray;

                GameObject pin = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pin.name = "Safety Pin — grab to pull";
                pin.transform.SetParent(extinguisherRoot.transform, false);
                pin.transform.localPosition = new Vector3(0.07f, 0.38f, 0.02f);
                pin.transform.localScale = new Vector3(0.025f, 0.025f, 0.025f);
                pin.GetComponent<Renderer>().sharedMaterial = MakeMaterial(new Color(0.85f, 0.76f, 0.28f));
                Collider defaultPinCollider = pin.GetComponent<Collider>();
                if (defaultPinCollider != null) UnityEngine.Object.DestroyImmediate(defaultPinCollider);
                SphereCollider pinCollider = pin.AddComponent<SphereCollider>();
                pinCollider.radius = 0.09f;
                pinCollider.isTrigger = true;
                Rigidbody pinBody = pin.AddComponent<Rigidbody>();
                pinBody.isKinematic = true;
                pinBody.useGravity = false;
                pin.AddComponent<XRGrabInteractable>();
                K3SafetyPinXRBridge pinBridge = pin.AddComponent<K3SafetyPinXRBridge>();
                pinBridge.SetTarget(extinguisher);
                EditorUtility.SetDirty(pinBridge);
                extinguisher.safetyPinVisual = pin;

                XRGrabInteractable grab = extinguisherRoot.AddComponent<XRGrabInteractable>();
                K3XRInputBridge xrBridge = extinguisherRoot.AddComponent<K3XRInputBridge>();
                xrBridge.SetExtinguisher(extinguisher);
                EditorUtility.SetDirty(xrBridge);
                EditorUtility.SetDirty(extinguisher);

                GameObject labelPlate = GameObject.CreatePrimitive(PrimitiveType.Cube);
                labelPlate.name = "Class Label";
                labelPlate.transform.SetParent(extinguisherRoot.transform, false);
                labelPlate.transform.localPosition = new Vector3(0f, 0.12f, -0.13f);
                labelPlate.transform.localScale = new Vector3(0.22f, 0.13f, 0.018f);
                labelPlate.GetComponent<Renderer>().sharedMaterial = MakeMaterial(colors[i]);
                UnityEngine.Object.DestroyImmediate(labelPlate.GetComponent<Collider>());

                GameObject labelText = new GameObject("Class Label Text");
                labelText.transform.SetParent(extinguisherRoot.transform, false);
                labelText.transform.localPosition = new Vector3(0f, 0.11f, -0.145f);
                labelText.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                CreateTextMesh(labelText.transform, agents[i].ToString().ToUpperInvariant(), 0.023f, Color.white, TextAnchor.MiddleCenter);

                GameObject stationLabel = new GameObject("Station Label");
                stationLabel.transform.SetParent(station.transform, false);
                stationLabel.transform.localPosition = new Vector3(-0.98f + i * 0.49f, 0.42f, -0.26f);
                CreateTextMesh(stationLabel.transform, names[i], 0.035f, colors[i], TextAnchor.MiddleCenter);
            }

            return station;
        }

        private static void BuildFallbackExtinguisherModel(Transform parent)
        {
            Material red = MakeMaterial(new Color(0.72f, 0.05f, 0.04f));
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            body.name = "Fallback APAR Cylinder";
            body.transform.SetParent(parent, false);
            body.transform.localPosition = new Vector3(0f, 0.22f, 0f);
            body.transform.localScale = new Vector3(0.19f, 0.22f, 0.19f);
            body.GetComponent<Renderer>().sharedMaterial = red;
            UnityEngine.Object.DestroyImmediate(body.GetComponent<Collider>());
        }

        private static void BuildHazardProp(Transform parent, K3FireClass fireClass)
        {
            GameObject propRoot = new GameObject("K3_Hazard_Source_" + fireClass);
            propRoot.transform.SetParent(parent, false);
            propRoot.transform.localPosition = Vector3.zero;

            Material wood = MakeMaterial(new Color(0.43f, 0.25f, 0.12f));
            Material dark = MakeMaterial(new Color(0.10f, 0.12f, 0.15f));
            Material metal = MakeMaterial(new Color(0.42f, 0.46f, 0.50f));
            Material accent = MakeMaterial(new Color(0.80f, 0.16f, 0.08f));

            switch (fireClass)
            {
                case K3FireClass.A:
                    MakePrimitive(propRoot.transform, PrimitiveType.Cube, "Wood Sample", new Vector3(0f, 0.10f, 0f), new Vector3(0.35f, 0.16f, 0.28f), wood);
                    MakePrimitive(propRoot.transform, PrimitiveType.Cube, "Paper Stack", new Vector3(0.03f, 0.20f, 0.02f), new Vector3(0.22f, 0.025f, 0.20f), MakeMaterial(new Color(0.86f, 0.83f, 0.73f)));
                    break;
                case K3FireClass.B:
                    MakePrimitive(propRoot.transform, PrimitiveType.Cylinder, "Flammable Liquid Container", new Vector3(0f, 0.16f, 0f), new Vector3(0.22f, 0.16f, 0.22f), accent);
                    break;
                case K3FireClass.C:
                    MakePrimitive(propRoot.transform, PrimitiveType.Cube, "Electrical Equipment", new Vector3(0f, 0.16f, 0f), new Vector3(0.42f, 0.28f, 0.22f), dark);
                    MakePrimitive(propRoot.transform, PrimitiveType.Cube, "Monitor Screen", new Vector3(0f, 0.18f, -0.12f), new Vector3(0.31f, 0.19f, 0.015f), MakeMaterial(new Color(0.10f, 0.32f, 0.40f)));
                    break;
                case K3FireClass.D:
                    MakePrimitive(propRoot.transform, PrimitiveType.Cube, "Metal Sample", new Vector3(0f, 0.12f, 0f), new Vector3(0.30f, 0.13f, 0.28f), metal);
                    MakePrimitive(propRoot.transform, PrimitiveType.Cube, "Metal Ingot", new Vector3(0.03f, 0.22f, 0.01f), new Vector3(0.20f, 0.07f, 0.14f), dark);
                    break;
                case K3FireClass.K:
                    MakePrimitive(propRoot.transform, PrimitiveType.Cylinder, "Cooking Pan", new Vector3(0f, 0.13f, 0f), new Vector3(0.28f, 0.04f, 0.28f), dark);
                    MakePrimitive(propRoot.transform, PrimitiveType.Cylinder, "Oil Surface", new Vector3(0f, 0.17f, 0f), new Vector3(0.22f, 0.012f, 0.22f), MakeMaterial(new Color(0.84f, 0.56f, 0.10f)));
                    MakePrimitive(propRoot.transform, PrimitiveType.Cube, "Pan Handle", new Vector3(0.31f, 0.14f, 0f), new Vector3(0.34f, 0.04f, 0.06f), wood);
                    break;
            }

            GameObject label = new GameObject("Hazard Class Label");
            label.transform.SetParent(propRoot.transform, false);
            label.transform.localPosition = new Vector3(0f, 0.42f, -0.25f);
            label.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            CreateTextMesh(label.transform, "KELAS " + fireClass, 0.055f, Color.white, TextAnchor.MiddleCenter);
        }

        private static GameObject BuildFireVisual(Transform parent, bool useExistingVfx)
        {
            GameObject fireRoot = new GameObject("K3_Fire_VFX");
            fireRoot.transform.SetParent(parent, false);
            fireRoot.transform.localPosition = new Vector3(0f, 0.42f, 0f);

            GameObject firePrefab = useExistingVfx ? AssetDatabase.LoadAssetAtPath<GameObject>(FireVfxPath) : null;
            if (firePrefab != null)
            {
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(firePrefab);
                instance.name = "Fire and Smoke VFX";
                instance.transform.SetParent(fireRoot.transform, false);
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localScale = Vector3.one * 0.65f;
            }
            else
            {
                ParticleSystem fire = fireRoot.AddComponent<ParticleSystem>();
                var main = fire.main;
                main.startLifetime = 0.8f;
                main.startSpeed = 1.2f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
                main.startColor = new Color(1f, 0.36f, 0.04f, 0.9f);
                main.maxParticles = 120;
                var emission = fire.emission;
                emission.rateOverTime = 45f;
                var shape = fire.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 18f;
                shape.radius = 0.16f;
                var renderer = fire.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = MakeParticleMaterial();
                fire.Play();
            }

            fireRoot.SetActive(false);
            return fireRoot;
        }

        private static GameObject BuildDesktopRig(Transform parent, Vector3 spawnPosition)
        {
            GameObject rig = new GameObject("K3_Desktop_Test_Rig");
            rig.transform.SetParent(parent, false);
            rig.transform.position = spawnPosition;
            CharacterController controller = rig.AddComponent<CharacterController>();
            controller.height = 1.7f;
            controller.radius = 0.28f;
            controller.center = new Vector3(0f, 0.85f, 0f);

            GameObject cameraObject = new GameObject("K3 Desktop Camera");
            cameraObject.transform.SetParent(rig.transform, false);
            cameraObject.transform.localPosition = new Vector3(0f, 1.55f, 0f);
            cameraObject.tag = "MainCamera";
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.nearClipPlane = 0.05f;
            camera.fieldOfView = 75f;
            cameraObject.AddComponent<AudioListener>();
            rig.AddComponent<K3DesktopPlayerController>();
            return rig;
        }

        private static K3HUD BuildHud(Transform cameraTransform, string objectName)
        {
            GameObject canvasObject = new GameObject(objectName);
            canvasObject.transform.SetParent(cameraTransform, false);
            canvasObject.transform.localPosition = new Vector3(0f, 0.28f, 1.35f);
            canvasObject.transform.localRotation = Quaternion.identity;
            canvasObject.transform.localScale = Vector3.one * 0.001f;

            Canvas canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 30;
            CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 10f;
            canvasObject.AddComponent<GraphicRaycaster>();

            RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();
            canvasRect.sizeDelta = new Vector2(900f, 320f);
            canvasRect.pivot = new Vector2(0.5f, 1f);

            GameObject panel = new GameObject("HUD Panel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(canvasObject.transform, false);
            RectTransform panelRect = panel.GetComponent<RectTransform>();
            panelRect.anchorMin = Vector2.zero;
            panelRect.anchorMax = Vector2.one;
            panelRect.offsetMin = Vector2.zero;
            panelRect.offsetMax = Vector2.zero;
            panel.GetComponent<Image>().color = new Color(0.025f, 0.045f, 0.065f, 0.88f);

            GameObject infoObject = new GameObject("HUD Information", typeof(RectTransform), typeof(Text));
            infoObject.transform.SetParent(panel.transform, false);
            RectTransform infoRect = infoObject.GetComponent<RectTransform>();
            infoRect.anchorMin = new Vector2(0.03f, 0.30f);
            infoRect.anchorMax = new Vector2(0.97f, 0.95f);
            infoRect.offsetMin = Vector2.zero;
            infoRect.offsetMax = Vector2.zero;
            Text info = infoObject.GetComponent<Text>();
            info.font = GetBuiltinFont();
            info.fontSize = 27;
            info.color = Color.white;
            info.alignment = TextAnchor.UpperLeft;
            info.horizontalOverflow = HorizontalWrapMode.Wrap;
            info.verticalOverflow = VerticalWrapMode.Overflow;
            info.text = "IMMERSIVE K3\nSiap memulai simulasi.";

            Button start = CreateButton(panel.transform, "MULAI (P)", new Vector2(0.04f, 0.04f), new Vector2(0.30f, 0.25f), new Color(0.08f, 0.42f, 0.24f));
            Button evacuate = CreateButton(panel.transform, "EVAKUASI (X)", new Vector2(0.34f, 0.04f), new Vector2(0.30f, 0.25f), new Color(0.65f, 0.18f, 0.10f));
            start.gameObject.SetActive(true);
            evacuate.gameObject.SetActive(false);

            K3HUD hud = canvasObject.AddComponent<K3HUD>();
            hud.SetUIReferences(info, start, evacuate);
            EditorUtility.SetDirty(hud);
            return hud;
        }

        private static Button CreateButton(Transform parent, string label, Vector2 anchorMin, Vector2 anchorMax, Color color)
        {
            GameObject buttonObject = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(parent, false);
            RectTransform rect = buttonObject.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            Image image = buttonObject.GetComponent<Image>();
            image.color = color;
            Button button = buttonObject.GetComponent<Button>();
            button.targetGraphic = image;

            GameObject textObject = new GameObject("Label", typeof(RectTransform), typeof(Text));
            textObject.transform.SetParent(buttonObject.transform, false);
            RectTransform textRect = textObject.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;
            Text text = textObject.GetComponent<Text>();
            text.font = GetBuiltinFont();
            text.fontSize = 23;
            text.fontStyle = FontStyle.Bold;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleCenter;
            text.text = label;
            return button;
        }

        private static Font GetBuiltinFont()
        {
            Font font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            if (font == null)
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return font;
        }

        private static GameObject BuildExitSign(Transform parent, Vector3 spawnPosition)
        {
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ExitSignPath);
            GameObject sign;
            if (model != null)
            {
                sign = (GameObject)PrefabUtility.InstantiatePrefab(model);
                sign.name = "03_Exit_Sign_Addition";
                sign.transform.SetParent(parent, true);
                sign.transform.position = spawnPosition + new Vector3(1.6f, 2.1f, 1.2f);
                sign.transform.rotation = Quaternion.identity;
                sign.transform.localScale = Vector3.one;
            }
            else
            {
                sign = new GameObject("03_Exit_Sign_Addition");
                sign.transform.SetParent(parent, false);
                sign.transform.position = spawnPosition + new Vector3(1.6f, 2.1f, 1.2f);
                GameObject panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
                panel.transform.SetParent(sign.transform, false);
                panel.transform.localScale = new Vector3(0.7f, 0.25f, 0.05f);
                panel.GetComponent<Renderer>().sharedMaterial = MakeMaterial(new Color(0.04f, 0.45f, 0.18f));
                UnityEngine.Object.DestroyImmediate(panel.GetComponent<Collider>());
                CreateTextMesh(sign.transform, "EXIT", 0.10f, Color.white, TextAnchor.MiddleCenter);
            }
            return sign;
        }

        private static List<SurfaceCandidate> FindSurfaceCandidates()
        {
            Transform[] all = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var result = new List<SurfaceCandidate>();
            foreach (Transform candidate in all)
            {
                if (candidate == null || candidate.GetComponentInParent<Canvas>() != null)
                    continue;
                string n = candidate.name.ToLowerInvariant();
                int priority;
                if (n.Contains("table with drawers") || n.Contains("lab table") || n == "table") priority = 0;
                else if (n.Contains("water shelf") || n.Contains("water_shelf")) priority = 1;
                else if (n.Contains("shelf showcase")) priority = 2;
                else if (n == "shelf" || n.StartsWith("shelf ")) priority = 3;
                else continue;

                Renderer[] renderers = candidate.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0)
                    continue;

                Bounds bounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                    bounds.Encapsulate(renderers[i].bounds);

                if (bounds.size.x < 0.25f || bounds.size.z < 0.25f || bounds.size.y > 4.5f)
                    continue;

                result.Add(new SurfaceCandidate
                {
                    source = candidate,
                    bounds = bounds,
                    topCenter = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z),
                    priority = priority,
                    rotation = candidate.rotation
                });
            }
            return result;
        }

        private static List<SurfaceCandidate> ChooseFiveSurfaces(List<SurfaceCandidate> candidates)
        {
            var selected = new List<SurfaceCandidate>();
            foreach (int priority in new[] { 0, 1, 2, 3 })
            {
                List<SurfaceCandidate> group = candidates.Where(c => c.priority == priority).ToList();
                while (group.Count > 0 && selected.Count < 5)
                {
                    SurfaceCandidate next;
                    if (selected.Count == 0)
                        next = group.OrderBy(c => c.topCenter.z).ThenBy(c => c.topCenter.x).First();
                    else
                        next = group.OrderByDescending(c => selected.Min(s => Vector3.Distance(s.topCenter, c.topCenter))).First();

                    bool tooClose = selected.Any(s => Vector3.Distance(s.topCenter, next.topCenter) < 1.25f);
                    group.Remove(next);
                    if (!tooClose)
                        selected.Add(next);
                }
                if (selected.Count >= 5)
                    break;
            }
            return selected;
        }

        private static Bounds GetSceneBounds(out bool found)
        {
            Renderer[] renderers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            found = renderers.Length > 0;
            if (!found)
                return new Bounds(Vector3.zero, new Vector3(12f, 3f, 12f));

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                if (renderers[i].gameObject.name.Contains("K3_"))
                    continue;
                bounds.Encapsulate(renderers[i].bounds);
            }
            return bounds;
        }

        private static ParticleSystem CreateSprayEffect(Transform parent)
        {
            GameObject sprayObject = new GameObject("APAR Spray Particle");
            sprayObject.transform.SetParent(parent, false);
            sprayObject.transform.localPosition = new Vector3(0f, 0f, 0.12f);
            sprayObject.transform.localRotation = Quaternion.identity;
            ParticleSystem particles = sprayObject.AddComponent<ParticleSystem>();
            var main = particles.main;
            main.loop = true;
            main.startLifetime = 0.35f;
            main.startSpeed = 5f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.07f);
            main.startColor = new Color(0.83f, 0.93f, 1f, 0.85f);
            main.maxParticles = 80;
            var emission = particles.emission;
            emission.rateOverTime = 140f;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 5f;
            shape.radius = 0.015f;
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = MakeParticleMaterial();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            return particles;
        }

        private static GameObject MakePrimitive(Transform parent, PrimitiveType type, string name, Vector3 localPosition, Vector3 localScale, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            Collider collider = go.GetComponent<Collider>();
            if (collider != null) UnityEngine.Object.DestroyImmediate(collider);
            return go;
        }

        private static Material MakeMaterial(Color color)
        {
            const string folder = "Assets/ImmersiveK3LabSafeVR/GeneratedMaterials";
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder("Assets/ImmersiveK3LabSafeVR", "GeneratedMaterials");

            Color32 color32 = color;
            string suffix = color32.r.ToString("X2") + color32.g.ToString("X2") + color32.b.ToString("X2");
            string path = folder + "/M_K3_" + suffix + ".mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
                return existing;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            if (shader == null) shader = Shader.Find("Hidden/InternalErrorShader");
            Material mat = new Material(shader) { color = color };
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static Material MakeParticleMaterial()
        {
            const string folder = "Assets/ImmersiveK3LabSafeVR/GeneratedMaterials";
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder("Assets/ImmersiveK3LabSafeVR", "GeneratedMaterials");
            const string path = folder + "/M_K3_Particle_Unlit.mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
                return existing;
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
            if (shader == null) shader = Shader.Find("Hidden/InternalErrorShader");
            Material material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void CreateTextMesh(Transform parent, string value, float characterSize, Color color, TextAnchor anchor)
        {
            TextMesh mesh = parent.gameObject.AddComponent<TextMesh>();
            mesh.text = value;
            mesh.fontSize = 48;
            mesh.characterSize = characterSize;
            mesh.color = color;
            mesh.anchor = anchor;
            mesh.alignment = TextAlignment.Center;
            mesh.richText = false;
            mesh.font = GetBuiltinFont();
            MeshRenderer renderer = parent.gameObject.GetComponent<MeshRenderer>();
            if (renderer != null)
                renderer.sharedMaterial = mesh.font != null ? mesh.font.material : null;
        }

        private static void RemoveChildColliders(GameObject model)
        {
            Collider[] colliders = model.GetComponentsInChildren<Collider>(true);
            foreach (Collider col in colliders)
                UnityEngine.Object.DestroyImmediate(col);
        }

        private sealed class SurfaceCandidate
        {
            public Transform source;
            public Bounds bounds;
            public Vector3 topCenter;
            public int priority;
            public Quaternion rotation;
        }
    }
}
#endif
