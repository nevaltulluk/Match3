using System;
using System.Collections.Generic;
using Code.ServiceLocator;
using UnityEngine;

namespace Code.Events
{
    public class EventBus : IService
    {
        private readonly Dictionary<Type, List<object>> _events = new();
        private readonly Dictionary<Type, List<Action>> _noArgsEvents = new();
        private readonly List<Type> _emptied = new();

        public bool IsReady { get; set; } = true;

        public void Subscribe<T>(Action<T> action)
        {
            Type t = typeof(T);
            if (!_events.TryGetValue(t, out List<object> list))
            {
                list = new List<object>();
                _events[t] = list;
            }

            list.Add(action);
        }

        public void Subscribe<T>(Action action)
        {
            Type t = typeof(T);
            if (!_noArgsEvents.TryGetValue(t, out List<Action> list))
            {
                list = new List<Action>();
                _noArgsEvents[t] = list;
            }

            list.Add(action);
        }

        public void Unsubscribe<T>(Action<T> action)
        {
            Type t = typeof(T);
            if (!_events.TryGetValue(t, out List<object> list))
            {
                return;
            }

            list.Remove(action);
            if (list.Count == 0)
            {
                _events.Remove(t);
            }
        }

        public void Unsubscribe<T>(Action action)
        {
            Type t = typeof(T);
            if (!_noArgsEvents.TryGetValue(t, out List<Action> list))
            {
                return;
            }

            list.Remove(action);
            if (list.Count == 0)
            {
                _noArgsEvents.Remove(t);
            }
        }

        // The bus outlives every scene, so a handler on an object that has since been destroyed
        // stays subscribed and keeps being invoked. Wiping the bus on scene load would fix that
        // by also throwing away genuinely persistent listeners, and the failure mode - a feature
        // that just stops working - is far harder to find than the leak it was guarding against.
        // So only the provably dead handlers go, and each one is named in the log.
        public int PruneDeadSubscribers()
        {
            return Prune(_events) + Prune(_noArgsEvents);
        }

        private int Prune<T>(Dictionary<Type, List<T>> channel) where T : class
        {
            int removed = 0;
            _emptied.Clear();

            foreach (KeyValuePair<Type, List<T>> entry in channel)
            {
                List<T> handlers = entry.Value;

                for (int i = handlers.Count - 1; i >= 0; i--)
                {
                    if (!IsDead(handlers[i] as Delegate, out string owner))
                    {
                        continue;
                    }

                    Debug.LogWarning(
                        $"[{nameof(EventBus)}] {owner} was destroyed without unsubscribing from " +
                        $"{entry.Key.Name}. Unsubscribe in OnDestroy.");

                    handlers.RemoveAt(i);
                    removed++;
                }

                if (handlers.Count == 0)
                {
                    _emptied.Add(entry.Key);
                }
            }

            for (int i = 0; i < _emptied.Count; i++)
            {
                channel.Remove(_emptied[i]);
            }

            _emptied.Clear();
            return removed;
        }

        // Only a destroyed UnityEngine.Object is provably dead. A plain C# listener or a static
        // handler is assumed deliberate, which is exactly what keeps persistent subscribers alive
        // across a scene swap.
        private static bool IsDead(Delegate handler, out string owner)
        {
            owner = null;

            if (handler == null)
            {
                return false;
            }

            // ReferenceEquals, not ==: a destroyed object is still managed-alive but compares equal
            // to null under Unity's operator, and that difference is the entire signal here. Using
            // == would report every non-Unity listener as dead and quietly unsubscribe it.
            UnityEngine.Object unityOwner = handler.Target as UnityEngine.Object;
            if (ReferenceEquals(unityOwner, null) || unityOwner != null)
            {
                return false;
            }

            owner = $"{handler.Target.GetType().Name}.{handler.Method.Name}";
            return true;
        }

        public void Fire<T>(T data)
        {
            Type t = typeof(T);

            if (_events.TryGetValue(t, out List<object> withArgs))
            {
                foreach (object action in withArgs.ToArray())
                {
                    ((Action<T>)action).Invoke(data);
                }
            }

            if (_noArgsEvents.TryGetValue(t, out List<Action> noArgs))
            {
                foreach (Action action in noArgs.ToArray())
                {
                    action.Invoke();
                }
            }
        }

        public void Fire<T>()
        {
            Type t = typeof(T);
            if (!_noArgsEvents.TryGetValue(t, out List<Action> noArgs))
            {
                return;
            }

            foreach (Action action in noArgs.ToArray())
            {
                action.Invoke();
            }
        }
    }
}
