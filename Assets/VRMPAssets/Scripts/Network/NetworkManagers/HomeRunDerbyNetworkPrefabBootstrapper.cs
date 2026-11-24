using Unity.Netcode;
using UnityEngine;

/// <summary>接続開始前にホームランダービー用Prefabを登録します。</summary>
public class HomeRunDerbyNetworkPrefabBootstrapper : MonoBehaviour
{
    [SerializeField] NetworkObject[] requiredPrefabs;

    public void RegisterRequiredPrefabs(NetworkManager networkManager)
    {
        if (networkManager == null || networkManager.NetworkConfig == null || networkManager.NetworkConfig.Prefabs == null)
        {
            Debug.LogError("NetworkManagerまたはNetworkConfigが初期化されていません。", this);
            return;
        }

        if (requiredPrefabs == null || requiredPrefabs.Length == 0)
        {
            Debug.LogError("登録対象のNetworkPrefabが設定されていません。", this);
            return;
        }

        foreach (NetworkObject prefab in requiredPrefabs)
        {
            if (prefab == null)
            {
                Debug.LogError("登録するNetworkPrefabが設定されていません。", this);
                continue;
            }

            bool isRegistered = false;
            foreach (NetworkPrefab registeredPrefab in networkManager.NetworkConfig.Prefabs.Prefabs)
            {
                if (registeredPrefab.Prefab == prefab.gameObject)
                {
                    isRegistered = true;
                    break;
                }
            }

            if (isRegistered)
            {
                Debug.Log($"NetworkPrefab確認済み: {prefab.name}", this);
                continue;
            }

            if (networkManager.IsListening)
            {
                Debug.LogError($"接続開始後にPrefabを登録できません: {prefab.name}", this);
                continue;
            }

            networkManager.AddNetworkPrefab(prefab.gameObject);
            Debug.Log($"NetworkPrefabを登録しました: {prefab.name}", this);
        }
    }
}
