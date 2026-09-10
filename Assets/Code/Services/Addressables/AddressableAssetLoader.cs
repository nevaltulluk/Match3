using System;
using System.Collections.Generic;
using Code.ServiceLocator;
using UnityEngine;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityAddressables = UnityEngine.AddressableAssets.Addressables;

namespace Code.Addressables
{
    public class AddressableAssetLoader : IService
    {
        private readonly Dictionary<object, AsyncOperationHandle> _handles = new();

        public bool IsReady { get; set; } = true;

        public bool TryLoad<T>(string address, out T asset) where T : UnityEngine.Object
        {
            asset = null;
            try
            {
                AsyncOperationHandle<T> handle = UnityAddressables.LoadAssetAsync<T>(address);
                asset = handle.WaitForCompletion();

                if (asset == null)
                {
                    if (handle.IsValid())
                    {
                        UnityAddressables.Release(handle);
                    }

                    Debug.LogWarning($"Addressable asset not found: {address}");
                    return false;
                }

                _handles[asset] = handle;
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"Addressable load failed: {address}\n{e}");
                asset = null;
                return false;
            }
        }

        public AsyncOperationHandle<T> LoadAsync<T>(string address) where T : UnityEngine.Object
        {
            AsyncOperationHandle<T> handle = UnityAddressables.LoadAssetAsync<T>(address);
            handle.Completed += operation =>
            {
                if (operation.Status == AsyncOperationStatus.Succeeded && operation.Result != null)
                {
                    _handles[operation.Result] = operation;
                }
            };
            return handle;
        }

        public void Release(UnityEngine.Object asset)
        {
            if (asset == null)
            {
                return;
            }

            if (_handles.TryGetValue(asset, out AsyncOperationHandle handle))
            {
                if (handle.IsValid())
                {
                    UnityAddressables.Release(handle);
                }

                _handles.Remove(asset);
            }
            else
            {
                UnityAddressables.Release(asset);
            }
        }

        public void ReleaseAll()
        {
            foreach (AsyncOperationHandle handle in _handles.Values)
            {
                if (handle.IsValid())
                {
                    UnityAddressables.Release(handle);
                }
            }

            _handles.Clear();
        }
    }
}
