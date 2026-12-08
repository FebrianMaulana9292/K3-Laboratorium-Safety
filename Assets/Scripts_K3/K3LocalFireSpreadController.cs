using System;
using System.Collections.Generic;
using UnityEngine;
using ImmersiveK3;

/// <summary>
/// Activates local fire-spread VFX packages for the currently active K3FireZone.
/// It does not replace or modify K3GameManager. It observes K3FireZone.IsActive,
/// so the spread automatically stops when the zone is extinguished, stopped, or evacuated.
/// </summary>
[DisallowMultipleComponent]
public sealed class K3LocalFireSpreadController : MonoBehaviour
{
    [Header("Pengaturan Penyebaran Api Lokal")]
    [SerializeField] private bool enableLocalizedSpread = true;
    [Min(0f)] [SerializeField] private float firstSpreadDelaySeconds = 12f;
    [Min(0.1f)] [SerializeField] private float spreadIntervalSeconds = 6f;
    [Min(0)] [SerializeField] private int maxSpreadPackages = 4;

    [Header("Debug")]
    [SerializeField] private bool logSpreadEvents = true;

    private K3FireZone[] fireZones = Array.Empty<K3FireZone>();
    private K3FireZone trackedZone;
    private GameObject[] trackedSpreadPackages = Array.Empty<GameObject>();
    private int activatedPackageCount;
    private float elapsedForCurrentZone;
    private float nextSpreadTime;

    private void Awake()
    {
        RefreshFireZones();
        DisableAllSpreadPackagesInScene();
    }

    private void Update()
    {
        if (!enableLocalizedSpread)
            return;

        K3FireZone currentlyActiveZone = FindActiveZone();
        if (currentlyActiveZone != trackedZone)
            BindToZone(currentlyActiveZone);

        if (trackedZone == null || !trackedZone.IsActive)
            return;

        elapsedForCurrentZone += Time.deltaTime;
        if (activatedPackageCount >= trackedSpreadPackages.Length)
            return;

        if (elapsedForCurrentZone < nextSpreadTime)
            return;

        GameObject nextPackage = trackedSpreadPackages[activatedPackageCount];
        ActivateSpreadPackage(nextPackage);
        activatedPackageCount++;
        nextSpreadTime = firstSpreadDelaySeconds + (activatedPackageCount * spreadIntervalSeconds);

        if (logSpreadEvents && nextPackage != null)
        {
            Debug.Log(
                "K3 Fire Spread: " + nextPackage.name + " aktif pada zona kelas " + trackedZone.fireClass + ".",
                this);
        }
    }

    private void OnDisable()
    {
        StopTrackedSpreadPackages();
        trackedZone = null;
        trackedSpreadPackages = Array.Empty<GameObject>();
    }

    /// <summary>Refreshes cached zones if they were added after this component initialized.</summary>
    public void RefreshFireZones()
    {
        fireZones = FindObjectsByType<K3FireZone>(FindObjectsSortMode.None);
    }

    private K3FireZone FindActiveZone()
    {
        if (fireZones == null || fireZones.Length == 0)
            RefreshFireZones();

        K3FireZone result = null;
        foreach (K3FireZone zone in fireZones)
        {
            if (zone == null || !zone.IsActive)
                continue;

            // The current K3 scenario system is designed to activate one zone at a time.
            if (result != null && result != zone)
            {
                Debug.LogWarning(
                    "K3 Fire Spread: lebih dari satu K3FireZone aktif. Penyebaran lokal hanya mengikuti zona pertama yang ditemukan.",
                    this);
                return result;
            }

            result = zone;
        }

        return result;
    }

    private void BindToZone(K3FireZone zone)
    {
        StopTrackedSpreadPackages();

        trackedZone = zone;
        trackedSpreadPackages = Array.Empty<GameObject>();
        activatedPackageCount = 0;
        elapsedForCurrentZone = 0f;
        nextSpreadTime = Mathf.Max(0f, firstSpreadDelaySeconds);

        if (trackedZone == null)
            return;

        string classCode = trackedZone.fireClass.ToString();
        string areaName = "K3_FireSpreadArea_" + classCode;
        Transform spreadArea = FindDeepChild(trackedZone.transform, areaName);

        if (spreadArea == null)
        {
            if (logSpreadEvents)
            {
                Debug.Log(
                    "K3 Fire Spread: " + areaName + " belum dibuat. Zona " + classCode + " tetap berjalan tanpa VFX rambatan lokal.",
                    trackedZone);
            }
            return;
        }

        trackedSpreadPackages = FindSpreadPackages(spreadArea, classCode);
        if (maxSpreadPackages > 0 && trackedSpreadPackages.Length > maxSpreadPackages)
        {
            Array.Resize(ref trackedSpreadPackages, maxSpreadPackages);
        }

        foreach (GameObject package in trackedSpreadPackages)
            SetSpreadPackageActive(package, false);

        if (logSpreadEvents)
        {
            Debug.Log(
                "K3 Fire Spread: zona " + classCode + " terhubung dengan " + trackedSpreadPackages.Length + " paket VFX rambatan.",
                trackedZone);
        }
    }

    private void DisableAllSpreadPackagesInScene()
    {
        if (fireZones == null)
            return;

        foreach (K3FireZone zone in fireZones)
        {
            if (zone == null)
                continue;

            string classCode = zone.fireClass.ToString();
            Transform area = FindDeepChild(zone.transform, "K3_FireSpreadArea_" + classCode);
            if (area == null)
                continue;

            GameObject[] packages = FindSpreadPackages(area, classCode);
            foreach (GameObject package in packages)
                SetSpreadPackageActive(package, false);
        }
    }

    private static GameObject[] FindSpreadPackages(Transform spreadArea, string classCode)
    {
        if (spreadArea == null)
            return Array.Empty<GameObject>();

        string requiredPrefix = "K3_Fire_VFX_Spread_" + classCode;
        Transform[] descendants = spreadArea.GetComponentsInChildren<Transform>(true);
        List<GameObject> packages = new List<GameObject>();

        foreach (Transform item in descendants)
        {
            if (item == null || !item.name.StartsWith(requiredPrefix, StringComparison.Ordinal))
                continue;

            packages.Add(item.gameObject);
        }

        packages.Sort((left, right) => string.Compare(left.name, right.name, StringComparison.Ordinal));
        return packages.ToArray();
    }

    private static Transform FindDeepChild(Transform parent, string targetName)
    {
        if (parent == null)
            return null;
        if (string.Equals(parent.name, targetName, StringComparison.Ordinal))
            return parent;

        foreach (Transform child in parent)
        {
            Transform found = FindDeepChild(child, targetName);
            if (found != null)
                return found;
        }

        return null;
    }

    private void StopTrackedSpreadPackages()
    {
        if (trackedSpreadPackages == null)
            return;

        foreach (GameObject package in trackedSpreadPackages)
            SetSpreadPackageActive(package, false);
    }

    private static void ActivateSpreadPackage(GameObject package)
    {
        SetSpreadPackageActive(package, true);
    }

    private static void SetSpreadPackageActive(GameObject package, bool active)
    {
        if (package == null)
            return;

        ParticleSystem[] systems = package.GetComponentsInChildren<ParticleSystem>(true);
        if (!active)
        {
            foreach (ParticleSystem system in systems)
            {
                if (system != null)
                    system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            if (package.activeSelf)
                package.SetActive(false);
            return;
        }

        if (!package.activeSelf)
            package.SetActive(true);

        // Explicit Play makes the duplicated fire and smoke particle systems start reliably
        // even when their original prefab's Play On Awake setting differs.
        systems = package.GetComponentsInChildren<ParticleSystem>(true);
        foreach (ParticleSystem system in systems)
        {
            if (system == null)
                continue;

            system.Clear(true);
            system.Play(true);
        }
    }
}
