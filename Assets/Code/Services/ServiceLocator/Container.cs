using System;
using System.Collections.Generic;
using UnityEngine;

namespace Code.ServiceLocator
{
    [DefaultExecutionOrder(-2)]
    public abstract class Container : MonoBehaviour
    {
        [Tooltip("Authored data this container hands out. Dropped in here rather than referenced by " +
                 "every view that reads it.")]
        [SerializeField] private ScriptableObject[] _assets;

        private Dictionary<Type, IService> _services;
        private Dictionary<Type, ScriptableObject> _assetsByType;

        protected virtual void Awake()
        {
            _services = new Dictionary<Type, IService>();
            RegisterAssets();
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

        // Assets are a second, deliberately dumber channel: no construction, no readiness, nothing to
        // inject - a view asks for the data it reads and gets the asset the inspector points at. They
        // are keyed by their concrete type because that is all a ScriptableObject[] field can carry.
        public T ResolveAsset<T>() where T : ScriptableObject
        {
            if (!_assetsByType.TryGetValue(typeof(T), out ScriptableObject asset))
            {
                throw new InvalidOperationException(
                    "Asset: " + typeof(T) + " is not registered in " + GetType().Name + "!");
            }

            return (T)asset;
        }

        // Same failure policy as Register: a null slot or a duplicate means the container itself is
        // wrong, and that is worth stopping for rather than discovering through whichever asset won.
        private void RegisterAssets()
        {
            _assetsByType = new Dictionary<Type, ScriptableObject>();

            if (_assets == null)
            {
                return;
            }

            for (int i = 0; i < _assets.Length; i++)
            {
                if (_assets[i] == null)
                {
                    throw new InvalidOperationException(
                        "Asset slot " + i + " is empty in " + GetType().Name + "!");
                }

                Type type = _assets[i].GetType();

                if (_assetsByType.ContainsKey(type))
                {
                    throw new InvalidOperationException(
                        "Asset: " + type + " is already registered in " + GetType().Name + "!");
                }

                _assetsByType.Add(type, _assets[i]);
            }
        }
    }
}
