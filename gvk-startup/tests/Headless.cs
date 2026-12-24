// Only the disposable loader test compiles these stand-ins in place of
// Unity's native scene objects. The GVK parser and callbacks run under Mono.
using System;
using System.IO;

namespace UnityEngine
{
    public class MonoBehaviour
    {
        public bool enabled = true;
        public GameObject gameObject;
    }
    public class GameObject
    {
        public GameObject(string name) { }
        public T AddComponent<T>() where T : MonoBehaviour, new() { return new T { gameObject = this }; }
    }
    public static class Object
    {
        public static void DontDestroyOnLoad(GameObject root) { }
        public static void Destroy(GameObject root) { }
    }
    public static class Time { public static float realtimeSinceStartup = 1f; }
    public static class Debug
    {
        public static void LogWarning(string message) { throw new Exception(message); }
    }
    public static class Application
    {
        public static readonly string dataPath =
            Path.GetDirectoryName(Path.GetDirectoryName(typeof(Application).Assembly.Location)).Replace('\\', '/');
    }
}
