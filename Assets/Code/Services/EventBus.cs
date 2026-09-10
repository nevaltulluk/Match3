using System;
using System.Collections.Generic;
using Code.ServiceLocator;

namespace Code
{
    public class EventBus : IService
    {
        private readonly Dictionary<Type, List<object>> _events = new();
        private readonly Dictionary<Type, List<Action>> _noArgsEvents = new();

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

        public void Clear()
        {
            _events.Clear();
            _noArgsEvents.Clear();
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
