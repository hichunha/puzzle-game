using System;

namespace LevelGen.AI
{
    /// <summary>
    /// JSON is abstracted so the AI code stays independent of Unity. In Unity, LevelAIBootstrap installs a
    /// JsonUtility-based provider; the console tool installs a System.Text.Json-based one.
    /// NOTE: JsonUtility may only be called from Unity's main thread, so save/load on the main thread.
    /// </summary>
    public interface IJsonProvider
    {
        string Serialize(object value, bool pretty);
        T Deserialize<T>(string json);
    }

    public static class Json
    {
        public static IJsonProvider Provider;

        public static string To(object value, bool pretty)
        {
            Check();
            return Provider.Serialize(value, pretty);
        }

        public static T From<T>(string json)
        {
            Check();
            return Provider.Deserialize<T>(json);
        }

        private static void Check()
        {
            if (Provider == null)
                throw new InvalidOperationException(
                    "Json.Provider is not set. In Unity use LevelAIBootstrap.Ensure(); in the console it is set in Program.");
        }
    }
}
