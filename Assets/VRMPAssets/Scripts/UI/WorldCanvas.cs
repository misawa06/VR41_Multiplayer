using System.Collections.Generic;
using UnityEngine;

namespace XRMultiplayer
{
    public class WorldCanvas : MonoBehaviour
    {
        [SerializeField] Transform m_PlayerNameTagsParent;
        [SerializeField] float m_nameTagOffsetHeight = 0.3f;
        readonly Dictionary<PlayerNameTag, XRINetworkPlayer> playerDictionary = new Dictionary<PlayerNameTag, XRINetworkPlayer>();
        readonly List<PlayerNameTag> m_StaleNameTags = new List<PlayerNameTag>();

        private void OnEnable()
        {
            XRINetworkGameManager.Connected.Subscribe(OnConnectedUpdate);
            if (XRINetworkGameManager.Instance != null)
                XRINetworkGameManager.Instance.OnPlayerStateChanged += ConnectedPlayerStateChange;
        }

        private void OnDisable()
        {
            XRINetworkGameManager.Connected.Unsubscribe(OnConnectedUpdate);
            if (XRINetworkGameManager.Instance != null)
                XRINetworkGameManager.Instance.OnPlayerStateChanged -= ConnectedPlayerStateChange;
        }

        void OnConnectedUpdate(bool connected)
        {
            if (!connected)
            {
                foreach (var kvp in playerDictionary)
                {
                    if (kvp.Key != null)
                        Destroy(kvp.Key.gameObject);
                }
                playerDictionary.Clear();
            }
        }

        void ConnectedPlayerStateChange(ulong playerId, bool connected)
        {
            if (!connected)
            {
                if (!RemovePlayerNameTag(playerId))
                {
                    Utils.Log($"Failed to Remove Player with id {playerId}.", 1);
                }
            }
        }

        bool RemovePlayerNameTag(ulong playerId)
        {
            foreach (var key in playerDictionary.Keys)
            {
                if (key == null)
                    continue;

                if (key.playerId == playerId)
                {
                    playerDictionary.Remove(key);
                    Destroy(key.gameObject);

                    return true;
                }
            }
            return false;
        }

        public void SetupPlayerNameTag(XRINetworkPlayer player, PlayerNameTag nameTag)
        {
            if (player == null || nameTag == null || m_PlayerNameTagsParent == null)
                return;

            nameTag.SetupNameTag(player);
            nameTag.transform.SetParent(m_PlayerNameTagsParent);

            if (!playerDictionary.ContainsKey(nameTag))
            {
                playerDictionary.Add(nameTag, player);
            }

            if (player.IsLocalPlayer)
            {
                nameTag.gameObject.SetActive(false);
            }
        }

        private void Update()
        {
            m_StaleNameTags.Clear();
            foreach (var kvp in playerDictionary)
            {
                if (kvp.Key == null || kvp.Value == null || kvp.Value.head == null)
                {
                    m_StaleNameTags.Add(kvp.Key);
                    continue;
                }

                kvp.Key.transform.position = kvp.Value.head.position + Vector3.up * m_nameTagOffsetHeight;
                kvp.Key.UpdateVoice(kvp.Value.playerVoiceAmp);

            }

            foreach (PlayerNameTag staleTag in m_StaleNameTags)
            {
                if (staleTag != null)
                    Destroy(staleTag.gameObject);
                playerDictionary.Remove(staleTag);
            }
        }
    }
}
