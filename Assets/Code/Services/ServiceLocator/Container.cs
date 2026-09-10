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

        public void Register(IService service)
        {
            if (_services.ContainsKey(service.GetType()))
            {
                Debug.LogError("Service: " + service.GetType() + " already exists!");
                return;
            }
            _services.Add(service.GetType(), service);
        }
    
        public T Resolve<T>() where T:IService
        {
            if (!_services.TryGetValue(typeof(T), out IService service))
            {
                throw new InvalidOperationException(
                    "Service: " + typeof(T) + " is not registered in " + GetType().Name + "!");
            }

            return (T) service;
        }
    }
}
