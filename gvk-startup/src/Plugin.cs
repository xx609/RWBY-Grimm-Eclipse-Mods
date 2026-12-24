using System;
using System.Reflection;
using UnityEngine;

[assembly: AssemblyTitle("GVK Startup")]
[assembly: AssemblyVersion("1.0.0.0")]

public static class GvkStartupPlugin
{
    private static GvkStartup.Watcher watcher;

    public static void Start()
    {
        if (watcher != null) return;
        var tracker = new GvkStartup.PluginTracker(Application.dataPath);
        var root = new GameObject("GVK Startup");
        UnityEngine.Object.DontDestroyOnLoad(root);
        watcher = root.AddComponent<GvkStartup.Watcher>();
        watcher.Tracker = tracker;
        watcher.Save();
    }

    public static void Stop()
    {
        if (watcher == null) return;
        // GVK updates the flag before invoking Stop, including our own flag.
        watcher.Save();
        watcher.enabled = false;
        UnityEngine.Object.Destroy(watcher.gameObject);
        watcher = null;
    }
}

namespace GvkStartup
{
    public sealed class Watcher : MonoBehaviour
    {
        internal PluginTracker Tracker;
        private float retryAt;

        private void LateUpdate()
        {
            if (Time.realtimeSinceStartup >= retryAt) Save();
        }

        // Closing Unity must not be mistaken for a menu click.
        private void OnApplicationQuit() { Save(); }

        internal void Save()
        {
            try { Tracker.Sync(); }
            catch (Exception error)
            {
                Debug.LogWarning("[GVK Startup] Could not save plugin choices. " + error.Message);
                retryAt = Time.realtimeSinceStartup + 5f;
            }
        }
    }
}
