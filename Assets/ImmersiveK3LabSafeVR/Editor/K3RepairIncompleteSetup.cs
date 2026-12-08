#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using ImmersiveK3;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ImmersiveK3.Editor
{
    /// <summary>
    /// Completes a partially-created ImmersiveK3_Additions hierarchy.
    /// It never moves, renames, disables, or deletes objects outside that root.
    /// Existing zone anchors (including Zone A) are reused.
    /// </summary>
    public static class K3RepairIncompleteSetup
    {
        private const string RootName = "ImmersiveK3_Additions";
        private const string ExtinguisherModelPath = "Assets/fire_extinguisher (1).glb";
        private const float MinSurfaceSpacing = 1.15f;

        private static readonly K3FireClass[] Classes =
        {
            K3FireClass.A, K3FireClass.B, K3FireClass.C, K3FireClass.D, K3FireClass.K
        };

        private static readonly string[] ZoneLabels =
        {
            "Zona A — Benda Padat", "Zona B — Cairan Mudah Terbakar",
            "Zona C — Peralatan Listrik", "Zona D — Logam",
            "Zona K — Minyak dan Lemak Memasak"
        };

        [MenuItem("Tools/Immersive K3/Repair - Complete Missing Setup", priority = 3)]
        public static void Repair()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Repair tidak tersedia", "Hentikan Play Mode terlebih dahulu.", "OK");
                return;
            }

            if (!EditorSceneManager.GetActiveScene().IsValid() || !EditorSceneManager.GetActiveScene().isLoaded)
            {
                EditorUtility.DisplayDialog("Scene belum terbuka", "Buka Laboratory Scene terlebih dahulu.", "OK");
                return;
            }

            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Repair Immersive K3 setup");
            int createdZones = 0;
            int createdVisuals = 0;
            List<string> failures = new List<string>();

            try
            {
                GameObject root = GameObject.Find(RootName);
                if (root == null)
                {
                    root = new GameObject(RootName);
                    Undo.RegisterCreatedObjectUndo(root, "Create Immersive K3 additions root");
                }

                Transform zonesRoot = GetOrCreateChild(root.transform, "01_Fire_Zones_and_Anchors");
                Bounds roomBounds = GetRoomBounds(root.transform, out bool hasBounds);
                float floorY = hasBounds ? roomBounds.min.y : 0f;
                List<SurfaceCandidate> candidates = FindSurfaceCandidates(root.transform);
                List<Vector3> reservedPositions = new List<Vector3>();

                // Preserve existing anchor positions. This includes the user's current Zone A.
                foreach (K3FireClass fireClass in Classes)
                {
                    Transform existing = zonesRoot.Find("K3_ZoneAnchor_" + fireClass);
                    if (existing != null)
                        reservedPositions.Add(existing.position);
                }

                List<K3FireZone> zones = new List<K3FireZone>();
                for (int i = 0; i < Classes.Length; i++)
                {
                    K3FireClass fireClass = Classes[i];
                    try
                    {
                        string anchorName = "K3_ZoneAnchor_" + fireClass;
                        Transform anchor = zonesRoot.Find(anchorName);
                        bool isNewAnchor = anchor == null;

                        if (isNewAnchor)
                        {
                            GameObject anchorObject = new GameObject(anchorName);
                            Undo.RegisterCreatedObjectUndo(anchorObject, "Create fire zone " + fireClass);
                            anchorObject.transform.SetParent(zonesRoot, false);
                            SurfaceCandidate selected = ChooseNextSurface(candidates, reservedPositions);
                            if (selected != null)
                            {
                                anchorObject.transform.position = selected.topCenter;
                                anchorObject.transform.rotation = selected.rotation;
                            }
                            else
                            {
                                anchorObject.transform.position = FallbackZonePosition(i, roomBounds, hasBounds, floorY);
                            }
                            anchor = anchorObject.transform;
                            reservedPositions.Add(anchor.position);
                            createdZones++;
                        }

                        K3FireZone zone = anchor.GetComponent<K3FireZone>();
                        if (zone == null)
                            zone = Undo.AddComponent<K3FireZone>(anchor.gameObject);
                        zone.fireClass = fireClass;
                        zone.zoneLabel = ZoneLabels[i];
                        zone.startingFireLevel = 10f;
                        zone.extinguishRate = 1.8f;

                        SphereCollider target = anchor.GetComponent<SphereCollider>();
                        if (target == null)
                            target = Undo.AddComponent<SphereCollider>(anchor.gameObject);
                        target.isTrigger = true;
                        target.radius = 0.72f;
                        target.center = new Vector3(0f, 0.42f, 0f);
                        zone.SetTargetCollider(target);

                        Transform hazard = anchor.Find("K3_Hazard_Source_" + fireClass);
                        if (hazard == null)
                        {
                            GameObject hazardObject = new GameObject("K3_Hazard_Source_" + fireClass);
                            Undo.RegisterCreatedObjectUndo(hazardObject, "Create hazard source " + fireClass);
                            hazardObject.transform.SetParent(anchor, false);
                            BuildHazard(hazardObject.transform, fireClass);
                            createdVisuals++;
                        }
                        else
                        {
                            EnsureHazardLabel(hazard, fireClass);
                        }

                        Transform fire = anchor.Find("K3_Fire_VFX");
                        if (fire == null)
                        {
                            GameObject fireObject = new GameObject("K3_Fire_VFX");
                            Undo.RegisterCreatedObjectUndo(fireObject, "Create fire VFX " + fireClass);
                            fireObject.transform.SetParent(anchor, false);
                            fireObject.transform.localPosition = new Vector3(0f, 0.55f, 0f);
                            BuildFireParticles(fireObject.transform);
                            fireObject.SetActive(false);
                            zone.SetFireVisual(fireObject);
                            createdVisuals++;
                        }
                        else
                        {
                            zone.SetFireVisual(fire.gameObject);
                        }

                        EditorUtility.SetDirty(zone);
                        zones.Add(zone);
                    }
                    catch (Exception ex)
                    {
                        string message = "Zona " + fireClass + " gagal: " + ex.GetType().Name + " — " + ex.Message;
                        failures.Add(message);
                        Debug.LogError("[Immersive K3 Repair] " + message + "\n" + ex.StackTrace);
                    }
                }

                K3Extinguisher[] extinguishers = Array.Empty<K3Extinguisher>();
                try
                {
                    Transform station = root.transform.Find("02_APAR_Station_5_Types");
                    if (station == null)
                    {
                        Vector3 stationPosition = hasBounds
                            ? new Vector3(roomBounds.center.x, floorY, roomBounds.max.z - Mathf.Max(0.8f, roomBounds.size.z * 0.06f))
                            : new Vector3(0f, floorY, 3.5f);
                        GameObject stationObject = new GameObject("02_APAR_Station_5_Types");
                        Undo.RegisterCreatedObjectUndo(stationObject, "Create APAR station");
                        stationObject.transform.SetParent(root.transform, false);
                        stationObject.transform.position = stationPosition;
                        BuildStation(stationObject.transform);
                    }
                    else
                    {
                        EnsureStationComplete(station);
                    }
                    extinguishers = root.GetComponentsInChildren<K3Extinguisher>(true);
                }
                catch (Exception ex)
                {
                    string message = "APAR Station gagal: " + ex.GetType().Name + " — " + ex.Message;
                    failures.Add(message);
                    Debug.LogError("[Immersive K3 Repair] " + message + "\n" + ex.StackTrace);
                }

                try
                {
                    Camera desktopCamera = root.GetComponentInChildren<Camera>(true);
                    if (desktopCamera == null)
                    {
                        Vector3 spawn = hasBounds
                            ? new Vector3(roomBounds.center.x, floorY, roomBounds.min.z + Mathf.Max(1.25f, roomBounds.size.z * 0.10f))
                            : new Vector3(0f, floorY, -3f);
                        GameObject rig = BuildDesktopRig(root.transform, spawn);
                        desktopCamera = rig.GetComponentInChildren<Camera>(true);
                    }

                    if (desktopCamera != null && root.GetComponentInChildren<K3HUD>(true) == null)
                        BuildHUD(desktopCamera.transform);
                }
                catch (Exception ex)
                {
                    string message = "Desktop Rig/HUD gagal: " + ex.GetType().Name + " — " + ex.Message;
                    failures.Add(message);
                    Debug.LogError("[Immersive K3 Repair] " + message + "\n" + ex.StackTrace);
                }

                EnsureExitSign(root.transform, roomBounds, hasBounds, floorY);
                EnsureEventSystem(root.transform);
                EnsureXRInteractionManager(root.transform);

                K3GameManager manager = root.GetComponent<K3GameManager>();
                if (manager == null)
                    manager = Undo.AddComponent<K3GameManager>(root);
                K3HUD[] huds = root.GetComponentsInChildren<K3HUD>(true);
                manager.Configure(zones.Where(z => z != null).ToArray(), extinguishers, huds);
                EditorUtility.SetDirty(manager);

                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
                Selection.activeGameObject = root;
                Undo.CollapseUndoOperations(undoGroup);

                string summary = "Perbaikan selesai.\n\nZona berhasil tersedia: " + zones.Count + "/5" +
                                 "\nAnchor baru dibuat: " + createdZones +
                                 "\nVisual baru dibuat: " + createdVisuals +
                                 "\nAPAR ditemukan: " + extinguishers.Length +
                                 "\nDesktop HUD: " + (root.GetComponentInChildren<K3HUD>(true) != null ? "ada" : "belum ada");
                if (failures.Count > 0)
                    summary += "\n\nAda bagian yang perlu diperiksa di Console (" + failures.Count + " pesan).";
                summary += "\n\nRoom asli tidak dipindahkan atau dihapus. Simpan scene setelah memeriksa hasil.";
                EditorUtility.DisplayDialog("Immersive K3 — Repair selesai", summary, "OK");
                Debug.Log("[Immersive K3 Repair] " + summary);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorUtility.DisplayDialog("Repair terhenti", "Terjadi kesalahan: " + ex.Message + "\nPeriksa Console untuk detail.", "OK");
            }
        }

        private static Transform GetOrCreateChild(Transform parent, string name)
        {
            Transform child = parent.Find(name);
            if (child != null) return child;
            GameObject go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static void EnsureHazardLabel(Transform hazard, K3FireClass fireClass)
        {
            if (hazard.Find("Hazard Class Label") != null) return;
            GameObject label = new GameObject("Hazard Class Label");
            label.transform.SetParent(hazard, false);
            label.transform.localPosition = new Vector3(0f, 0.50f, -0.25f);
            label.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            CreateText(label.transform, "KELAS " + fireClass, 0.055f, Color.white);
        }

        private static void BuildHazard(Transform parent, K3FireClass fireClass)
        {
            Material wood = GetMaterial("Wood", new Color(0.43f, 0.25f, 0.12f));
            Material dark = GetMaterial("Dark", new Color(0.10f, 0.12f, 0.15f));
            Material metal = GetMaterial("Metal", new Color(0.48f, 0.51f, 0.54f));
            Material paper = GetMaterial("Paper", new Color(0.86f, 0.83f, 0.73f));
            Material accent = GetMaterial("HazardAccent", new Color(0.80f, 0.16f, 0.08f));

            switch (fireClass)
            {
                case K3FireClass.A:
                    Primitive(parent, PrimitiveType.Cube, "Wood Sample", new Vector3(0f, 0.10f, 0f), new Vector3(0.35f, 0.16f, 0.28f), wood);
                    Primitive(parent, PrimitiveType.Cube, "Paper Stack", new Vector3(0.03f, 0.20f, 0.02f), new Vector3(0.22f, 0.025f, 0.20f), paper);
                    break;
                case K3FireClass.B:
                    Primitive(parent, PrimitiveType.Cylinder, "Flammable Liquid Container (SIMULASI)", new Vector3(0f, 0.16f, 0f), new Vector3(0.22f, 0.16f, 0.22f), accent);
                    Primitive(parent, PrimitiveType.Cube, "Container Warning Label", new Vector3(0f, 0.18f, -0.115f), new Vector3(0.13f, 0.08f, 0.012f), paper);
                    break;
                case K3FireClass.C:
                    Primitive(parent, PrimitiveType.Cube, "Electrical Equipment", new Vector3(0f, 0.16f, 0f), new Vector3(0.42f, 0.28f, 0.22f), dark);
                    Primitive(parent, PrimitiveType.Cube, "Monitor Screen", new Vector3(0f, 0.18f, -0.12f), new Vector3(0.31f, 0.19f, 0.015f), GetMaterial("Screen", new Color(0.10f, 0.32f, 0.40f)));
                    Primitive(parent, PrimitiveType.Cylinder, "Cable Coil", new Vector3(0.28f, 0.06f, 0.06f), new Vector3(0.10f, 0.035f, 0.10f), accent);
                    break;
                case K3FireClass.D:
                    Primitive(parent, PrimitiveType.Cube, "Metal Sample Tray", new Vector3(0f, 0.10f, 0f), new Vector3(0.34f, 0.08f, 0.30f), metal);
                    Primitive(parent, PrimitiveType.Cube, "Metal Ingot", new Vector3(0.02f, 0.19f, 0f), new Vector3(0.20f, 0.10f, 0.14f), dark);
                    break;
                case K3FireClass.K:
                    Primitive(parent, PrimitiveType.Cylinder, "Cooking Pan", new Vector3(0f, 0.13f, 0f), new Vector3(0.28f, 0.04f, 0.28f), dark);
                    Primitive(parent, PrimitiveType.Cylinder, "Oil Surface (VISUAL SIMULATION)", new Vector3(0f, 0.17f, 0f), new Vector3(0.22f, 0.012f, 0.22f), GetMaterial("Oil", new Color(0.84f, 0.56f, 0.10f)));
                    Primitive(parent, PrimitiveType.Cube, "Pan Handle", new Vector3(0.31f, 0.14f, 0f), new Vector3(0.34f, 0.04f, 0.06f), wood);
                    break;
            }

            EnsureHazardLabel(parent, fireClass);
        }

        private static void BuildFireParticles(Transform parent)
        {
            Material fireMaterial = GetParticleMaterial("Fire", new Color(1f, 0.35f, 0.04f, 0.9f));
            GameObject flames = new GameObject("Flames");
            flames.transform.SetParent(parent, false);
            ParticleSystem fire = flames.AddComponent<ParticleSystem>();
            var main = fire.main;
            main.loop = true;
            main.startLifetime = 0.8f;
            main.startSpeed = 1.1f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.30f);
            main.startColor = new Color(1f, 0.35f, 0.04f, 0.92f);
            main.maxParticles = 100;
            var emission = fire.emission;
            emission.rateOverTime = 48f;
            var shape = fire.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 18f;
            shape.radius = 0.16f;
            fire.GetComponent<ParticleSystemRenderer>().sharedMaterial = fireMaterial;
            fire.Play();

            Material smokeMaterial = GetParticleMaterial("Smoke", new Color(0.28f, 0.30f, 0.32f, 0.28f));
            GameObject smokeObject = new GameObject("Smoke");
            smokeObject.transform.SetParent(parent, false);
            smokeObject.transform.localPosition = new Vector3(0f, 0.20f, 0f);
            ParticleSystem smoke = smokeObject.AddComponent<ParticleSystem>();
            var smokeMain = smoke.main;
            smokeMain.loop = true;
            smokeMain.startLifetime = 2.2f;
            smokeMain.startSpeed = 0.45f;
            smokeMain.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.26f);
            smokeMain.startColor = new Color(0.28f, 0.30f, 0.32f, 0.32f);
            smokeMain.maxParticles = 80;
            var smokeEmission = smoke.emission;
            smokeEmission.rateOverTime = 12f;
            var smokeShape = smoke.shape;
            smokeShape.shapeType = ParticleSystemShapeType.Cone;
            smokeShape.angle = 22f;
            smokeShape.radius = 0.12f;
            smoke.GetComponent<ParticleSystemRenderer>().sharedMaterial = smokeMaterial;
            smoke.Play();
        }

        private static void BuildStation(Transform station)
        {
            Material dark = GetMaterial("StationDark", new Color(0.10f, 0.13f, 0.16f));
            Material metal = GetMaterial("StationMetal", new Color(0.40f, 0.45f, 0.49f));
            if (station.Find("APAR Station Backboard") == null)
                Primitive(station, PrimitiveType.Cube, "APAR Station Backboard", new Vector3(0f, 1.05f, 0.2f), new Vector3(2.8f, 1.95f, 0.12f), dark);
            if (station.Find("APAR Station Base Shelf") == null)
                Primitive(station, PrimitiveType.Cube, "APAR Station Base Shelf", new Vector3(0f, 0.12f, 0f), new Vector3(2.9f, 0.12f, 0.48f), metal);
            if (station.Find("Station Title") == null)
            {
                GameObject title = new GameObject("Station Title");
                title.transform.SetParent(station, false);
                title.transform.localPosition = new Vector3(0f, 1.86f, -0.01f);
                CreateText(title.transform, "APAR STATION", 0.09f, Color.white);
            }

            K3ExtinguishingAgent[] agents =
            {
                K3ExtinguishingAgent.Water, K3ExtinguishingAgent.Foam,
                K3ExtinguishingAgent.CarbonDioxide, K3ExtinguishingAgent.SpecialDryPowder,
                K3ExtinguishingAgent.WetChemical
            };
            string[] names = { "APAR AIR — A", "APAR FOAM — B", "APAR CO₂ — C", "APAR POWDER KHUSUS — D", "APAR WET CHEMICAL — K" };
            Color[] colors =
            {
                new Color(0.13f, 0.42f, 0.86f), new Color(0.12f, 0.58f, 0.35f),
                new Color(0.90f, 0.68f, 0.13f), new Color(0.48f, 0.27f, 0.72f),
                new Color(0.82f, 0.25f, 0.19f)
            };

            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ExtinguisherModelPath);
            for (int i = 0; i < agents.Length; i++)
            {
                string objectName = "K3_APAR_" + agents[i];
                Transform existing = station.Find(objectName);
                if (existing != null)
                {
                    EnsureExtinguisherComponents(existing.gameObject, agents[i], names[i], colors[i]);
                    if (existing.Find("Class Label") == null)
                        Primitive(existing, PrimitiveType.Cube, "Class Label", new Vector3(0f, 0.12f, -0.13f), new Vector3(0.23f, 0.13f, 0.018f), GetMaterial("APARBand" + i, colors[i]));
                    if (existing.Find("Class Label Text") == null)
                        CreateTextChild(existing, "Class Label Text", agents[i].ToString().ToUpperInvariant(), new Vector3(0f, 0.115f, -0.145f), Quaternion.Euler(0f, 180f, 0f), 0.022f, Color.white);
                    if (station.Find("Station Label " + agents[i]) == null)
                        CreateTextChild(station, "Station Label " + agents[i], names[i], new Vector3(-1.05f + i * 0.525f, 0.42f, -0.27f), Quaternion.identity, 0.030f, colors[i]);
                    continue;
                }

                GameObject apar = new GameObject(objectName);
                Undo.RegisterCreatedObjectUndo(apar, "Create " + objectName);
                apar.transform.SetParent(station, false);
                apar.transform.localPosition = new Vector3(-1.05f + i * 0.525f, 0.19f, -0.10f);

                if (model != null)
                {
                    GameObject modelInstance = PrefabUtility.InstantiatePrefab(model) as GameObject;
                    if (modelInstance == null) modelInstance = UnityEngine.Object.Instantiate(model);
                    modelInstance.name = "APAR Model";
                    modelInstance.transform.SetParent(apar.transform, false);
                    modelInstance.transform.localPosition = Vector3.zero;
                    modelInstance.transform.localRotation = Quaternion.identity;
                    modelInstance.transform.localScale = Vector3.one;
                    RemoveColliders(modelInstance);
                }
                else
                {
                    BuildFallbackApar(apar.transform);
                }

                EnsureExtinguisherComponents(apar, agents[i], names[i], colors[i]);
                GameObject plate = Primitive(apar.transform, PrimitiveType.Cube, "Class Label", new Vector3(0f, 0.12f, -0.13f), new Vector3(0.23f, 0.13f, 0.018f), GetMaterial("APARBand" + i, colors[i]));
                CreateTextChild(apar.transform, "Class Label Text", agents[i].ToString().ToUpperInvariant(), new Vector3(0f, 0.115f, -0.145f), Quaternion.Euler(0f, 180f, 0f), 0.022f, Color.white);
                CreateTextChild(station, "Station Label " + agents[i], names[i], new Vector3(-1.05f + i * 0.525f, 0.42f, -0.27f), Quaternion.identity, 0.030f, colors[i]);
            }
        }

        private static void EnsureStationComplete(Transform station)
        {
            K3ExtinguishingAgent[] agents =
            {
                K3ExtinguishingAgent.Water, K3ExtinguishingAgent.Foam,
                K3ExtinguishingAgent.CarbonDioxide, K3ExtinguishingAgent.SpecialDryPowder,
                K3ExtinguishingAgent.WetChemical
            };
            string[] names = { "APAR AIR — A", "APAR FOAM — B", "APAR CO₂ — C", "APAR POWDER KHUSUS — D", "APAR WET CHEMICAL — K" };
            Color[] colors =
            {
                new Color(0.13f, 0.42f, 0.86f), new Color(0.12f, 0.58f, 0.35f),
                new Color(0.90f, 0.68f, 0.13f), new Color(0.48f, 0.27f, 0.72f),
                new Color(0.82f, 0.25f, 0.19f)
            };
            for (int i = 0; i < agents.Length; i++)
            {
                Transform apar = station.Find("K3_APAR_" + agents[i]);
                if (apar == null)
                {
                    BuildStation(station);
                    return;
                }
                EnsureExtinguisherComponents(apar.gameObject, agents[i], names[i], colors[i]);
            }
        }

        private static void EnsureExtinguisherComponents(GameObject apar, K3ExtinguishingAgent agent, string label, Color color)
        {
            CapsuleCollider capsule = apar.GetComponent<CapsuleCollider>();
            if (capsule == null) capsule = Undo.AddComponent<CapsuleCollider>(apar);
            capsule.direction = 1;
            capsule.center = new Vector3(0f, 0.22f, 0f);
            capsule.radius = 0.12f;
            capsule.height = 0.48f;

            Rigidbody body = apar.GetComponent<Rigidbody>();
            if (body == null) body = Undo.AddComponent<Rigidbody>(apar);
            body.isKinematic = true;
            body.useGravity = false;
            body.mass = 2.5f;

            K3Extinguisher extinguisher = apar.GetComponent<K3Extinguisher>();
            if (extinguisher == null) extinguisher = Undo.AddComponent<K3Extinguisher>(apar);
            extinguisher.agent = agent;
            extinguisher.displayName = label;
            extinguisher.effectiveRange = 5f;
            extinguisher.extinguishRate = 1.8f;

            Transform nozzle = apar.transform.Find("Nozzle Aim Point");
            if (nozzle == null)
            {
                GameObject nozzleObject = new GameObject("Nozzle Aim Point");
                nozzleObject.transform.SetParent(apar.transform, false);
                nozzleObject.transform.localPosition = new Vector3(0f, 0.32f, 0.14f);
                nozzle = nozzleObject.transform;
            }
            extinguisher.nozzle = nozzle;

            Transform spray = apar.transform.Find("Nozzle Aim Point/APAR Spray Particle");
            if (spray == null)
            {
                GameObject sprayObject = new GameObject("APAR Spray Particle");
                sprayObject.transform.SetParent(nozzle, false);
                sprayObject.transform.localPosition = new Vector3(0f, 0f, 0.12f);
                ParticleSystem ps = sprayObject.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.loop = true;
                main.startLifetime = 0.35f;
                main.startSpeed = 5f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.07f);
                main.startColor = new Color(0.83f, 0.93f, 1f, 0.85f);
                main.maxParticles = 80;
                var emission = ps.emission;
                emission.rateOverTime = 140f;
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 5f;
                shape.radius = 0.015f;
                ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = GetParticleMaterial("Spray", new Color(0.83f, 0.93f, 1f, 0.85f));
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                spray = sprayObject.transform;
            }
            extinguisher.sprayEffect = spray.GetComponent<ParticleSystem>();

            Transform pin = apar.transform.Find("Safety Pin — grab to pull");
            if (pin == null)
            {
                GameObject pinObject = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pinObject.name = "Safety Pin — grab to pull";
                pinObject.transform.SetParent(apar.transform, false);
                pinObject.transform.localPosition = new Vector3(0.07f, 0.38f, 0.02f);
                pinObject.transform.localScale = new Vector3(0.025f, 0.025f, 0.025f);
                pinObject.GetComponent<Renderer>().sharedMaterial = GetMaterial("SafetyPin", new Color(0.85f, 0.76f, 0.28f));
                Collider old = pinObject.GetComponent<Collider>();
                if (old != null) UnityEngine.Object.DestroyImmediate(old);
                SphereCollider pinCollider = pinObject.AddComponent<SphereCollider>();
                pinCollider.radius = 0.09f;
                pinCollider.isTrigger = true;
                Rigidbody pinBody = pinObject.AddComponent<Rigidbody>();
                pinBody.isKinematic = true;
                pinBody.useGravity = false;
                pinObject.AddComponent<XRGrabInteractable>();
                K3SafetyPinXRBridge pinBridge = pinObject.AddComponent<K3SafetyPinXRBridge>();
                pinBridge.SetTarget(extinguisher);
                pin = pinObject.transform;
            }
            else
            {
                K3SafetyPinXRBridge pinBridge = pin.GetComponent<K3SafetyPinXRBridge>();
                if (pinBridge == null) pinBridge = Undo.AddComponent<K3SafetyPinXRBridge>(pin.gameObject);
                pinBridge.SetTarget(extinguisher);
                if (pin.GetComponent<XRGrabInteractable>() == null) Undo.AddComponent<XRGrabInteractable>(pin.gameObject);
            }
            extinguisher.safetyPinVisual = pin.gameObject;

            if (apar.GetComponent<XRGrabInteractable>() == null) Undo.AddComponent<XRGrabInteractable>(apar);
            K3XRInputBridge bridge = apar.GetComponent<K3XRInputBridge>();
            if (bridge == null) bridge = Undo.AddComponent<K3XRInputBridge>(apar);
            bridge.SetExtinguisher(extinguisher);
            EditorUtility.SetDirty(extinguisher);
            EditorUtility.SetDirty(bridge);
        }

        private static void BuildFallbackApar(Transform parent)
        {
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            body.name = "Fallback APAR Cylinder";
            body.transform.SetParent(parent, false);
            body.transform.localPosition = new Vector3(0f, 0.22f, 0f);
            body.transform.localScale = new Vector3(0.19f, 0.22f, 0.19f);
            body.GetComponent<Renderer>().sharedMaterial = GetMaterial("FallbackAparRed", new Color(0.72f, 0.05f, 0.04f));
            UnityEngine.Object.DestroyImmediate(body.GetComponent<Collider>());
        }

        private static GameObject BuildDesktopRig(Transform parent, Vector3 spawn)
        {
            GameObject rig = new GameObject("K3_Desktop_Test_Rig");
            Undo.RegisterCreatedObjectUndo(rig, "Create desktop test rig");
            rig.transform.SetParent(parent, false);
            rig.transform.position = spawn;
            CharacterController character = rig.AddComponent<CharacterController>();
            character.height = 1.7f;
            character.radius = 0.28f;
            character.center = new Vector3(0f, 0.85f, 0f);
            GameObject cameraObject = new GameObject("K3 Desktop Camera");
            cameraObject.transform.SetParent(rig.transform, false);
            cameraObject.transform.localPosition = new Vector3(0f, 1.55f, 0f);
            cameraObject.tag = "MainCamera";
            cameraObject.AddComponent<Camera>().fieldOfView = 75f;
            if (UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length == 0)
                cameraObject.AddComponent<AudioListener>();
            rig.AddComponent<K3DesktopPlayerController>();
            return rig;
        }

        private static void BuildHUD(Transform cameraTransform)
        {
            GameObject canvasObject = new GameObject("K3_HUD_Desktop");
            Undo.RegisterCreatedObjectUndo(canvasObject, "Create desktop HUD");
            canvasObject.transform.SetParent(cameraTransform, false);
            canvasObject.transform.localPosition = new Vector3(0f, 0.28f, 1.35f);
            canvasObject.transform.localScale = Vector3.one * 0.001f;
            Canvas canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 30;
            canvasObject.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 10f;
            canvasObject.AddComponent<GraphicRaycaster>();
            RectTransform rect = canvasObject.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(900f, 320f);
            rect.pivot = new Vector2(0.5f, 1f);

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
            evacuate.gameObject.SetActive(false);
            K3HUD hud = canvasObject.AddComponent<K3HUD>();
            hud.SetUIReferences(info, start, evacuate);
            EditorUtility.SetDirty(hud);
        }

        private static Button CreateButton(Transform parent, string label, Vector2 min, Vector2 max, Color color)
        {
            GameObject buttonObject = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(parent, false);
            RectTransform rect = buttonObject.GetComponent<RectTransform>();
            rect.anchorMin = min;
            rect.anchorMax = max;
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

        private static void EnsureExitSign(Transform root, Bounds bounds, bool hasBounds, float floorY)
        {
            if (root.Find("03_Exit_Sign_Addition") != null) return;
            GameObject sign = new GameObject("03_Exit_Sign_Addition");
            Undo.RegisterCreatedObjectUndo(sign, "Create EXIT sign");
            sign.transform.SetParent(root, false);
            sign.transform.position = hasBounds
                ? new Vector3(bounds.max.x - 0.45f, floorY + 2.1f, bounds.center.z)
                : new Vector3(3f, floorY + 2.1f, 0f);
            GameObject panel = Primitive(sign.transform, PrimitiveType.Cube, "EXIT Panel", Vector3.zero, new Vector3(0.8f, 0.28f, 0.05f), GetMaterial("ExitGreen", new Color(0.04f, 0.45f, 0.18f)));
            CreateTextChild(sign.transform, "EXIT Text", "EXIT", new Vector3(0f, 0f, -0.031f), Quaternion.identity, 0.11f, Color.white);
        }

        private static void EnsureEventSystem(Transform root)
        {
            if (UnityEngine.Object.FindFirstObjectByType<EventSystem>() != null) return;
            GameObject eventObject = new GameObject("K3_EventSystem");
            Undo.RegisterCreatedObjectUndo(eventObject, "Create K3 EventSystem");
            eventObject.transform.SetParent(root, false);
            eventObject.AddComponent<EventSystem>();
            Type inputModule = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (inputModule != null) eventObject.AddComponent(inputModule);
            else eventObject.AddComponent<StandaloneInputModule>();
        }

        private static void EnsureXRInteractionManager(Transform root)
        {
            if (UnityEngine.Object.FindFirstObjectByType<XRInteractionManager>() != null) return;
            GameObject manager = new GameObject("K3_XR_Interaction_Manager");
            Undo.RegisterCreatedObjectUndo(manager, "Create XR Interaction Manager");
            manager.transform.SetParent(root, false);
            manager.AddComponent<XRInteractionManager>();
        }

        private static SurfaceCandidate ChooseNextSurface(List<SurfaceCandidate> candidates, List<Vector3> reserved)
        {
            var valid = candidates
                .Where(c => reserved.All(p => Vector3.Distance(p, c.topCenter) >= MinSurfaceSpacing))
                .OrderBy(c => c.priority)
                .ToList();
            if (valid.Count == 0) return null;
            if (reserved.Count == 0) return valid[0];
            return valid.OrderByDescending(c => reserved.Min(p => Vector3.Distance(p, c.topCenter))).First();
        }

        private static List<SurfaceCandidate> FindSurfaceCandidates(Transform additionsRoot)
        {
            Transform[] all = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            List<SurfaceCandidate> result = new List<SurfaceCandidate>();
            foreach (Transform candidate in all)
            {
                if (candidate == null || candidate == additionsRoot || candidate.IsChildOf(additionsRoot)) continue;
                if (candidate.GetComponentInParent<Canvas>() != null) continue;
                string n = candidate.name.ToLowerInvariant();
                int priority;
                if (n.Contains("table with drawers") || n.Contains("lab table") || n == "table") priority = 0;
                else if (n.Contains("water shelf") || n.Contains("water_shelf")) priority = 1;
                else if (n.Contains("shelf showcase")) priority = 2;
                else if (n == "shelf" || n.StartsWith("shelf ")) priority = 3;
                else continue;

                Renderer[] renderers = candidate.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0) continue;
                Bounds bounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
                if (bounds.size.x < 0.35f || bounds.size.z < 0.35f || bounds.size.y > 4.5f) continue;
                result.Add(new SurfaceCandidate
                {
                    topCenter = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z),
                    rotation = candidate.rotation,
                    priority = priority
                });
            }
            return result.OrderBy(c => c.priority).ToList();
        }

        private static Bounds GetRoomBounds(Transform additionsRoot, out bool found)
        {
            Renderer[] renderers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(r => r != null && !r.transform.IsChildOf(additionsRoot)).ToArray();
            found = renderers.Length > 0;
            if (!found) return new Bounds(Vector3.zero, new Vector3(12f, 3f, 12f));
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        private static Vector3 FallbackZonePosition(int index, Bounds bounds, bool hasBounds, float floorY)
        {
            Vector3 center = hasBounds ? bounds.center : Vector3.zero;
            float radiusX = hasBounds ? Mathf.Max(1f, bounds.extents.x * 0.48f) : 3f;
            float radiusZ = hasBounds ? Mathf.Max(1f, bounds.extents.z * 0.42f) : 3f;
            float angle = (index * 72f + 18f) * Mathf.Deg2Rad;
            return new Vector3(center.x + Mathf.Cos(angle) * radiusX, floorY + 0.95f, center.z + Mathf.Sin(angle) * radiusZ);
        }

        private static GameObject Primitive(Transform parent, PrimitiveType type, string name, Vector3 localPosition, Vector3 localScale, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;
            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = material;
            Collider collider = go.GetComponent<Collider>();
            if (collider != null) UnityEngine.Object.DestroyImmediate(collider);
            return go;
        }

        private static Material GetMaterial(string key, Color color)
        {
            const string parentFolder = "Assets/ImmersiveK3LabSafeVR";
            const string folder = parentFolder + "/GeneratedMaterials";
            if (!AssetDatabase.IsValidFolder(parentFolder)) AssetDatabase.CreateFolder("Assets", "ImmersiveK3LabSafeVR");
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(parentFolder, "GeneratedMaterials");
            string suffix = ((Color32)color).r.ToString("X2") + ((Color32)color).g.ToString("X2") + ((Color32)color).b.ToString("X2");
            string path = folder + "/M_K3_Repair_" + key + "_" + suffix + ".mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            if (shader == null) shader = Shader.Find("Hidden/InternalErrorShader");
            Material material = new Material(shader) { color = color };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Material GetParticleMaterial(string key, Color color)
        {
            const string parentFolder = "Assets/ImmersiveK3LabSafeVR";
            const string folder = parentFolder + "/GeneratedMaterials";
            if (!AssetDatabase.IsValidFolder(parentFolder)) AssetDatabase.CreateFolder("Assets", "ImmersiveK3LabSafeVR");
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(parentFolder, "GeneratedMaterials");
            string path = folder + "/M_K3_Repair_Particle_" + key + ".mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Hidden/InternalErrorShader");
            Material material = new Material(shader) { color = color };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void CreateText(Transform parent, string value, float size, Color color)
        {
            TextMesh mesh = parent.gameObject.AddComponent<TextMesh>();
            mesh.text = value;
            mesh.fontSize = 48;
            mesh.characterSize = size;
            mesh.color = color;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.font = GetBuiltinFont();
            MeshRenderer renderer = parent.GetComponent<MeshRenderer>();
            if (renderer != null && mesh.font != null) renderer.sharedMaterial = mesh.font.material;
        }

        private static void CreateTextChild(Transform parent, string name, string value, Vector3 localPosition, Quaternion localRotation, float size, Color color)
        {
            GameObject text = new GameObject(name);
            text.transform.SetParent(parent, false);
            text.transform.localPosition = localPosition;
            text.transform.localRotation = localRotation;
            CreateText(text.transform, value, size, color);
        }

        private static Font GetBuiltinFont()
        {
            Font font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return font;
        }

        private static void RemoveColliders(GameObject model)
        {
            foreach (Collider col in model.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(col);
        }

        private sealed class SurfaceCandidate
        {
            public Vector3 topCenter;
            public Quaternion rotation;
            public int priority;
        }
    }
}
#endif
