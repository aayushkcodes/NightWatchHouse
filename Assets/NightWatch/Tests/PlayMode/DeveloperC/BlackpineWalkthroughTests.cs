#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NightWatch.Blackpine;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace NightWatch.Tests.DeveloperC
{
    public sealed class BlackpineWalkthroughTests
    {
        [UnityTest]
        public IEnumerator OpensAndRunsTheAuthoredWalkthrough()
        {
            var scene = EditorSceneManager.LoadSceneInPlayMode(
                "Assets/NightWatch/World/Blackpine/BlackpineWalkthrough.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            Assert.That(scene.isLoaded, Is.True);
            var player = Object.FindFirstObjectByType<BlackpineWalkthrough>();
            Assert.That(player, Is.Not.Null);
            Assert.That(player.GetComponent<CharacterController>().height, Is.EqualTo(1.76f));
            Assert.That(Object.FindObjectsByType<BlackpineTarget>(FindObjectsSortMode.None).Length, Is.EqualTo(73));
            Assert.That(Object.FindObjectsByType<MeshCollider>(FindObjectsSortMode.None).Length, Is.EqualTo(412));
            var door = Object.FindObjectsByType<BlackpineTarget>(FindObjectsSortMode.None)
                .First(target => target.Prompt.EndsWith("Open [E]"));
            Assert.That(door.Activate(), Does.EndWith("opened"));
            yield return null;
            Assert.That(door.Prompt, Does.EndWith("Close [E]"));
            Assert.That(door.Activate(), Does.EndWith("closed"));
        }
    }
}
#endif