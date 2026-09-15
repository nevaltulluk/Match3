using System;
using System.Collections.Generic;
using UnityEngine;

namespace Code.ServiceLocator
{
    [DefaultExecutionOrder(-2)]
    public abstract class Container : MonoBehaviour
    {
        private Dictionary<Type, IService> _services;

        protected virtual void Awake()
        {
            _services = new Dictionary<Type, IService>();
        }

        // Keyed by T, not by the concrete runtime type, so Register<IFoo>(new Foo()) registers
        // behind the abstraction and Resolve<IFoo>() finds it. Left to inference,
        // Register(new Foo()) still keys on Foo, which is what every call site here wants today.
        //
        // Every failure throws, the same way Resolve does. A duplicate registration and a missing
        // service are one class of problem - the composition root is wrong - and the one that used
        // to log and carry on left you debugging whichever instance happened to win.
        public void Register<T>(T service) where T : IService
        {
            if (ReferenceEquals(service, null))
            {
                throw new ArgumentNullException(
                    nameof(service),
                    "Cannot register a null " + typeof(T) + " in " + GetType().Name + "!");
            }

            if (_services.ContainsKey(typeof(T)))
            {
                throw new InvalidOperationException(
                    "Service: " + typeof(T) + " is already registered in " + GetType().Name + "!");
            }

            _services.Add(typeof(T), service);
        }

        public T Resolve<T>() where T : IService
        {
            if (!_services.TryGetValue(typeof(T), out IService service))
            {
                throw new InvalidOperationException(
                    "Service: " + typeof(T) + " is not registered in " + GetType().Name + "!");
            }

            return (T)service;
        }
    }
}
