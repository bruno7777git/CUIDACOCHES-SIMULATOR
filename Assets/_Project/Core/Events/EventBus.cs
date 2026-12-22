using System;
using System.Collections.Generic;

namespace Cuidacoches.Core.Events
{
    public static class EventBus
    {
        private static readonly Dictionary<Type, List<Delegate>> Subscribers = new Dictionary<Type, List<Delegate>>();

        public static void Subscribe<T>(Action<T> handler) where T : struct
        {
            if (handler == null) return;
            var type = typeof(T);
            if (!Subscribers.TryGetValue(type, out var list))
            {
                list = new List<Delegate>();
                Subscribers[type] = list;
            }
            if (!list.Contains(handler))
            {
                list.Add(handler);
            }
        }

        public static void Unsubscribe<T>(Action<T> handler) where T : struct
        {
            if (handler == null) return;
            var type = typeof(T);
            if (Subscribers.TryGetValue(type, out var list))
            {
                list.Remove(handler);
                if (list.Count == 0)
                {
                    Subscribers.Remove(type);
                }
            }
        }

        public static void Publish<T>(in T evt) where T : struct
        {
            var type = typeof(T);
            if (!Subscribers.TryGetValue(type, out var list) || list.Count == 0) return;

            var snapshot = list.ToArray();
            for (int i = 0; i < snapshot.Length; i++)
            {
                if (snapshot[i] is Action<T> action)
                {
                    action(evt);
                }
            }
        }

        public static void ClearAll()
        {
            Subscribers.Clear();
        }
    }
}
