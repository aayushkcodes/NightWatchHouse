using System;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace NightWatch.PackageSetup
{
    public static class PackageInstaller
    {
        static AddAndRemoveRequest request;
        static double deadline;
        static bool reloadLocked;
        public static void Install()
        {
            // Run only in the disposable package host, before the game imports.
            EditorApplication.LockReloadAssemblies();
            reloadLocked = true;
            try
            {
                request = Client.AddAndRemove(new[] {
                    "com.unity.render-pipelines.universal@17.3.0",
                    "com.unity.inputsystem@1.20.1",
                    "com.unity.test-framework@1.6.0" });
                deadline = EditorApplication.timeSinceStartup + 600;
                EditorApplication.update += Poll;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                Finish(1);
            }
        }
        static void Poll()
        {
            if (!request.IsCompleted && EditorApplication.timeSinceStartup < deadline) return;
            EditorApplication.update -= Poll;
            int code = 1;
            try
            {
                if (!request.IsCompleted || request.Status != StatusCode.Success)
                    Debug.LogError("[NightWatchPackageSetup] " + (request.Error == null ? "UPM timed out." : request.Error.message));
                else
                {
                    AssetDatabase.SaveAssets();
                    Debug.Log("[NightWatchPackageSetup] Packages resolved successfully.");
                    code = 0;
                }
            }
            catch (Exception error) { Debug.LogException(error); }
            finally { Finish(code); }
        }
        static void Finish(int code)
        {
            EditorApplication.update -= Poll;
            if (reloadLocked)
            {
                reloadLocked = false;
                EditorApplication.UnlockReloadAssemblies();
            }
            EditorApplication.Exit(code);
        }
    }
}
