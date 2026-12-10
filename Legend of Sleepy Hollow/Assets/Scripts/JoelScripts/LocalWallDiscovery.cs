using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

public class LocalWallDiscovery : MonoBehaviour
{
    [Header("Discovery")]
    [Tooltip("Distance from the wall in world units, measured across the maze floor.")]
    [Min(0f)]
    [SerializeField] float _revealRadius = 3f;
    [Tooltip("Near-contact distance from the player's center to the wall across the maze floor.")]
    [Min(0f)]
    [SerializeField] float _contactRadius = 1.65f;

    [Header("Wall Components")]
    [SerializeField] Renderer _wallRenderer;
    [SerializeField] Collider _wallCollider;

    const string MessageName = "Maze.WallDiscovery";
    const byte SnapshotRequest = 0;
    const byte ContactRequest = 1;
    const byte WallReveal = 2;
    const byte WallRevealSnapshot = 3;
    static readonly Dictionary<ulong, LocalWallDiscovery> Walls = new Dictionary<ulong, LocalWallDiscovery>();
    static readonly HashSet<ulong> Revealed = new HashSet<ulong>();
    static readonly List<PendingContact> PendingContacts = new List<PendingContact>();
    static NetworkManager _manager;
    static CustomMessagingManager _messaging;
    static FastBufferWriter _writer;
    static bool _snapshotRequested;
    static int _networkFrame = -1;
    ulong _wallId;
    bool _contactRequested;

    struct PendingContact
    {
        public ulong ClientId;
        public ulong WallId;
        public float ExpiresAt;
    }

    void Awake()
    {
        _wallRenderer.enabled = false;
        _wallId = GetWallId();
        Walls.Add(_wallId, this);
    }

    void OnDestroy()
    {
        Walls.Remove(_wallId);
        Revealed.Remove(_wallId);
        for (int i = PendingContacts.Count - 1; i >= 0; i--)
        {
            if (PendingContacts[i].WallId == _wallId)
                PendingContacts.RemoveAt(i);
        }

        if (Walls.Count == 0)
        {
            StopMessaging();
            Revealed.Clear();
        }
    }

    void LateUpdate()
    {
        UpdateMessaging();
        NetworkManager manager = NetworkManager.Singleton;
        NetworkObject player = manager != null && manager.IsConnectedClient
            ? manager.LocalClient.PlayerObject : null;
        bool nearby = false;
        bool touching = false;

        if (player != null && player.IsSpawned && player.IsOwner)
        {
            float distanceSquared = DistanceSquared(player.transform.position);
            nearby = distanceSquared <= _revealRadius * _revealRadius;
            touching = distanceSquared <= _contactRadius * _contactRadius;
        }

        if (!touching)
            _contactRequested = false;
        else if (!_contactRequested && _messaging != null && !Revealed.Contains(_wallId))
        {
            _contactRequested = true;
            if (_manager.IsServer)
                TryReveal(_manager.LocalClientId, this);
            else
                SendWall(ContactRequest, _wallId, NetworkManager.ServerClientId);
        }

        bool visible = nearby || Revealed.Contains(_wallId);
        if (_wallRenderer.enabled != visible)
            _wallRenderer.enabled = visible;
    }

    float DistanceSquared(Vector3 position)
    {
        Vector3 offset = _wallCollider.ClosestPoint(position) - position;
        offset.y = 0f;
        return offset.sqrMagnitude;
    }

    ulong GetWallId()
    {
        // Authored maze walls have unique hierarchy names; never use runtime instance IDs or randomized string hashes.
        ulong hash = 14695981039346656037UL;
        HashName(ref hash, gameObject.scene.path);
        for (Transform node = transform; node != null; node = node.parent)
            HashName(ref hash, node.name);
        return hash;
    }

    static void HashName(ref ulong hash, string name)
    {
        unchecked
        {
            for (int i = 0; i < name.Length; i++)
                hash = (hash ^ name[i]) * 1099511628211UL;
            hash = (hash ^ '/') * 1099511628211UL;
        }
    }

    static void UpdateMessaging()
    {
        if (_networkFrame == Time.frameCount)
            return;
        _networkFrame = Time.frameCount;

        NetworkManager manager = NetworkManager.Singleton;
        CustomMessagingManager messaging = manager != null && manager.IsListening && !manager.ShutdownInProgress
            ? manager.CustomMessagingManager : null;
        if (_manager != manager || _messaging != messaging)
        {
            StopMessaging();
            if (messaging != null)
            {
                _manager = manager;
                _messaging = messaging;
                _writer = new FastBufferWriter(9, Allocator.Persistent);
                _messaging.RegisterNamedMessageHandler(MessageName, ReceiveMessage);
                _manager.OnPreShutdown += StopMessaging;
                Revealed.Clear();
                foreach (LocalWallDiscovery wall in Walls.Values)
                    wall._contactRequested = false;
            }
        }

        if (_messaging == null)
            return;

        if (!_snapshotRequested && !_manager.IsServer && _manager.IsConnectedClient)
        {
            _snapshotRequested = true;
            _writer.Truncate(0);
            _writer.WriteValueSafe(SnapshotRequest);
            _messaging.SendNamedMessage(MessageName, NetworkManager.ServerClientId, _writer);
        }

        if (_manager.IsServer)
            RetryContacts();
    }

    static void StopMessaging()
    {
        if (_messaging != null)
        {
            _messaging.UnregisterNamedMessageHandler(MessageName);
            _writer.Dispose();
        }
        if (_manager != null)
            _manager.OnPreShutdown -= StopMessaging;
        _manager = null;
        _messaging = null;
        _snapshotRequested = false;
        PendingContacts.Clear();
    }

    static void ReceiveMessage(ulong sender, FastBufferReader reader)
    {
        if (_manager == null || !reader.TryBeginRead(1))
            return;
        reader.ReadValueSafe(out byte kind);
        // Netcode's consumed named-message header remains included in the reader length.
        int remaining = reader.Length - reader.Position;

        if (_manager.IsServer)
        {
            if (!_manager.ConnectedClients.ContainsKey(sender))
                return;
            if (kind == SnapshotRequest && remaining == 0)
            {
                foreach (ulong wallId in Revealed)
                    SendWall(WallRevealSnapshot, wallId, sender);
            }
            else if (kind == ContactRequest && remaining == sizeof(ulong) && reader.TryBeginRead(sizeof(ulong)))
            {
                reader.ReadValueSafe(out ulong wallId);
                if (Walls.TryGetValue(wallId, out LocalWallDiscovery wall))
                    RequestContact(sender, wall);
            }
        }
        else if (
            sender == NetworkManager.ServerClientId
            && (kind == WallReveal || kind == WallRevealSnapshot)
            && remaining == sizeof(ulong)
            && reader.TryBeginRead(sizeof(ulong))
        )
        {
            reader.ReadValueSafe(out ulong wallId);
            if (
                Walls.ContainsKey(wallId)
                && Revealed.Add(wallId)
                && kind == WallReveal
            )
                SoundManager.PlayWallReveal();
        }
    }

    static void RequestContact(ulong sender, LocalWallDiscovery wall)
    {
        if (TryReveal(sender, wall))
            return;
        for (int i = 0; i < PendingContacts.Count; i++)
        {
            if (PendingContacts[i].ClientId == sender && PendingContacts[i].WallId == wall._wallId)
                return;
        }

        PendingContacts.Add(new PendingContact
        {
            ClientId = sender,
            WallId = wall._wallId,
            ExpiresAt = Time.unscaledTime + 0.5f
        });
    }

    static void RetryContacts()
    {
        for (int i = PendingContacts.Count - 1; i >= 0; i--)
        {
            PendingContact contact = PendingContacts[i];
            if (!_manager.ConnectedClients.ContainsKey(contact.ClientId) ||
                !Walls.TryGetValue(contact.WallId, out LocalWallDiscovery wall) ||
                Time.unscaledTime > contact.ExpiresAt || TryReveal(contact.ClientId, wall))
                PendingContacts.RemoveAt(i);
        }
    }

    static bool TryReveal(ulong sender, LocalWallDiscovery wall)
    {
        if (Revealed.Contains(wall._wallId))
            return true;
        if (!_manager.ConnectedClients.TryGetValue(sender, out NetworkClient client))
            return false;
        NetworkObject player = client.PlayerObject;
        if (player == null || !player.IsSpawned ||
            wall.DistanceSquared(player.transform.position) > wall._contactRadius * wall._contactRadius)
            return false;

        Revealed.Add(wall._wallId);
        SoundManager.PlayWallReveal();
        _writer.Truncate(0);
        _writer.WriteValueSafe(WallReveal);
        _writer.WriteValueSafe(wall._wallId);
        _messaging.SendNamedMessageToAll(MessageName, _writer);
        return true;
    }

    static void SendWall(byte kind, ulong wallId, ulong recipient)
    {
        _writer.Truncate(0);
        _writer.WriteValueSafe(kind);
        _writer.WriteValueSafe(wallId);
        _messaging.SendNamedMessage(MessageName, recipient, _writer);
    }
}
