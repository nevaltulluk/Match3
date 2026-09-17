using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Code.ServiceLocator;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace Code.AssetLoading
{
    public class AddressableAssetLoader : IService
    {
        // Keyed by address, because that is what a handle is actually for. Keying by the loaded
        // asset meant two addresses resolving to the same object overwrote each other and one
        // handle could never be released. The reverse map is what keeps Release(Object) working
        // for callers that only ever held the asset.
        private readonly Dictionary<string, AsyncOperationHandle> _handles = new();
        private readonly Dictionary<UnityEngine.Object, string> _addresses = new();

        public bool IsReady { get; set; } = true;

        public async Task<T> LoadAssetAsync<T>(string address) where T : UnityEngine.Object
        {
            try
            {
                AsyncOperationHandle<T> handle = Addressables.LoadAssetAsync<T>(address);
                T asset = await handle.Task;

                if (asset == null)
                {
                    if (handle.IsValid())
                    {
                        Addressables.Release(handle);
                    }

                    Debug.LogWarning($"Addressable asset not found: {address}");
                    return null;
                }

                Track(address, asset, handle);
                return asset;
            }
            catch (Exception e)
            {
                Debug.LogError($"Addressable load failed: {address}\n{e}");
                return null;
            }
        }

        // Blocks the calling thread until the asset is there. Kept for callers that genuinely have
        // nowhere to await from; anything on the boot path should use LoadAssetAsync instead, or a
        // remote catalog turns this into a visible stall.
        public bool TryLoad<T>(string address, out T asset) where T : UnityEngine.Object
        {
            asset = null;
            try
            {
                AsyncOperationHandle<T> handle = Addressables.LoadAssetAsync<T>(address);
                asset = handle.WaitForCompletion();

                if (asset == null)
                {
                    if (handle.IsValid())
                    {
                        Addressables.Release(handle);
                    }

                    Debug.LogWarning($"Addressable asset not found: {address}");
                    return false;
                }

                Track(address, asset, handle);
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
            AsyncOperationHandle<T> handle = Addressables.LoadAssetAsync<T>(address);
            handle.Completed += operation =>
            {
                if (operation.Status == AsyncOperationStatus.Succeeded && operation.Result != null)
                {
                    Track(address, operation.Result, operation);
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

            if (_addresses.TryGetValue(asset, out string address))
            {
                Release(address);
                return;
            }

            Addressables.Release(asset);
        }

        public void Release(string address)
        {
            if (!_handles.TryGetValue(address, out AsyncOperationHandle handle))
            {
                return;
            }

            if (handle.Result is UnityEngine.Object asset)
            {
                _addresses.Remove(asset);
            }

            _handles.Remove(address);

            if (handle.IsValid())
            {
                Addressables.Release(handle);
            }
        }

        public void ReleaseAll()
        {
            foreach (AsyncOperationHandle handle in _handles.Values)
            {
                if (handle.IsValid())
                {
                    Addressables.Release(handle);
                }
            }

            _handles.Clear();
            _addresses.Clear();
        }

        // Loading the same address twice hands back the same asset with a second handle, so the
        // first one is released rather than leaked. The reverse map only ever points at the
        // address currently holding the asset.
        private void Track<T>(string address, T asset, AsyncOperationHandle handle) where T : UnityEngine.Object
        {
            if (_handles.TryGetValue(address, out AsyncOperationHandle existing))
            {
                if (existing.IsValid())
                {
                    Addressables.Release(existing);
                }
            }

            _handles[address] = handle;
            _addresses[asset] = address;
        }
    }
}
