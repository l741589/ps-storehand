using System;
using UnityEngine;

namespace Storehand.Game
{
    internal static class ShLog
    {
        private const string Tag = "[STOREHAND] ";

        public static void Info(string message)
        {
            Debug.Log(Tag + message);
        }

        public static void Warn(string message)
        {
            Debug.LogWarning(Tag + message);
        }

        public static void Error(string where, Exception e)
        {
            Debug.LogError(Tag + where + ": " + e);
        }
    }
}
