# Minigame integration: what plugs in, and what you still build

**Short version:** Joel's code keeps a shared list of players and their scores.
Your minigame reads that list and reports points. Your movement, spawning,
rules, timers, and effects stay in your own scripts.

**It is not a complete multiplayer system for any minigame you drop in.**
The shared-session route below reuses the overworld's Unity Netcode connection.
The `PlayerInfoBridge` route only gives you local data, not a connection.

## Start here

- **Keeping the overworld connection?** Follow sections 1–5. This is the route
  that already has a way to send points back.
- **Using different networking?** Read section 6 before relying on the bridge.
  The return path to the overworld is not implemented.
- **Just showing a scoreboard?** Use section 7.

Examples below are instructions for a teammate, not scripts already added to
their minigame.

## 1. What the existing code actually does

When a host starts in `OverworldJ`:

1. The existing `NetworkManager` handles connections and its configured player
   prefab. `SessionManager` approves connections and requests a player object.
2. `GameSessionManager` spawns `Assets/Overworld/Prefabs/GameSession.prefab`.
3. `PlayerRoster` on that object holds the roster. Only the server writes the
   networked list; connected clients receive copies.
4. Connecting clients claim an available roster seat. Disconnecting releases
   the seat but keeps its name, team, points, and `PlayerId`.

`GameSession` is the container. `PlayerRoster` is the API your scripts call.
There is no separate `GameSession` class you need to inherit from.

The roster calls `DontDestroyOnLoad`, so it is designed to follow a running
session between scenes. **That does not implement the scene transition itself.**
I found no completed overworld-to-minigame-to-overworld travel flow in the
current scripts. The maze's `Loader` uses ordinary local scene loads.

For shared-session integration, the host needs coordinated Netcode scene
loading, with the existing connection kept alive. Opening a minigame directly
in the editor does not create a session or roster.

Do not start a second `NetworkManager` alongside the overworld one. Some
minigame scenes currently contain their own managers; that needs integration
work, not a blanket assumption that every scene already works unchanged.

## 2. Which data belongs to which player?

`PlayerRoster.Local.Snapshot()` returns copies of `PlayerRosterEntry` rows:

| Field | Use it for |
|---|---|
| `ClientId` (`ulong`) | Matching a currently connected Netcode client to its player object |
| `PlayerId` (`int`) | Looking up a roster seat and awarding that seat points |
| `Username` (`string`) | Display text, not an identifier |
| `Team` (`GameTeam`) | `GameTeam.Mortal` or `GameTeam.Ghost` |
| `Points` (`int`) | That seat's accumulated score |

**Do not match players by username or array position.** Names can change or
repeat. Do not assume `PlayerId` equals `ClientId`.

On a player's `NetworkBehaviour`, use that object's `OwnerClientId`:

```csharp
PlayerRosterEntry? entry =
    PlayerRoster.Local?.FindByClientId(OwnerClientId);

if (entry.HasValue)
{
    int playerId = entry.Value.PlayerId;
    string displayName = entry.Value.Username;
    GameTeam team = entry.Value.Team;
    // Use these in your own player component.
}
```

That is the association: **network object's owner → ClientId → roster row**.
For the local player, `PlayerRoster.Local.LocalPlayerId` gives the seat ID,
or `-1` while no seat is available. `FindByPlayerId(id)` looks up a known seat.

A `PlayerId` is stable for that seat during this session, not a saved account
ID. Reconnection is not authenticated identity restoration: the code assigns
the first available seat, which might belong to a different previous player.

### “How do I add players to my minigame?”

A roster row is data. It does not instantiate a character.

- **Reusing an existing network player:** add your own minigame component to
  the relevant prefab and use the owner lookup above.
- **Making separate minigame avatars:** your host-side spawner creates them
  and gives each avatar ownership matching its roster row's `ClientId`.

For example, inside your own spawner, after the roster and scene are ready:

```csharp
// avatarPrefab is your NetworkObject prefab, registered with the session's
// NetworkManager. Run once on the server for the current participants.
if (!NetworkManager.Singleton.IsServer || PlayerRoster.Local == null) return;

foreach (PlayerRosterEntry entry in PlayerRoster.Local.Snapshot())
{
    if (entry.ClientId == PlayerRoster.UnclaimedClientId) continue;

    NetworkObject avatar = Instantiate(avatarPrefab);
    avatar.SpawnWithOwnership(entry.ClientId, destroyWithScene: true);
}
```

This fragment needs `using Unity.Netcode;` and an `avatarPrefab` field of type
`NetworkObject` in your own `MonoBehaviour`. It creates additional owned
avatars, not replacements for Netcode's existing `PlayerObject`. Your spawner
still chooses positions, prevents duplicate spawns, and handles departures.
Do not run `Instantiate` independently on every client for networked avatars.

Your avatar's own `NetworkBehaviour` can then use the owner lookup above.
Movement replication and local-input ownership checks are still your job.
Prefab registration is a shared setup change to coordinate with Joel; it does
not require editing `PlayerRoster.cs`.

**Filter empty seats.** The prefab seeds four rows, even with only one player
connected. An empty row has `ClientId == PlayerRoster.UnclaimedClientId`.
Client ID `0` is the host, not an empty seat.

## 3. Where do teammates put their code?

In their own minigame folder, on their own scene objects or prefabs.
These are **C# method calls**, not terminal commands or Unity Console commands.

Keep one small integration component between your game and the roster:

- Your game owns its rules, characters, timer, and round score.
- Your integration component reads player IDs/teams and reports final points.
- Joel's roster owns shared names, teams, and accumulated points.

Call the scoring API from your existing pickup, goal, or round-finished method.
Do not put minigame logic inside `GameSessionManager`, `PlayerRoster`, or the
bridge. You do not need to subclass or modify those scripts to use them.

This is a code-ownership convention, not access control. Developers with
repository access can still edit shared files; agree that shared-code changes
go through Joel/review.

### Reading once and listening for updates

`PlayerRoster.Local` can be null before network spawn. Read the current data
when your scene starts, and listen for later changes. The event handler takes
two arguments:

```csharp
using UnityEngine;

public class MyMinigameRosterReader : MonoBehaviour
{
    void OnEnable() => PlayerRoster.PlayerRosterUpdated += OnRosterUpdated;
    void OnDisable() => PlayerRoster.PlayerRosterUpdated -= OnRosterUpdated;
    void Start() => Refresh();

    void OnRosterUpdated(object sender, PlayerRoster.PlayerRosterUpdatedArgs e)
        => Refresh();

    void Refresh()
    {
        if (PlayerRoster.Local == null) return;

        foreach (PlayerRosterEntry entry in PlayerRoster.Local.Snapshot())
        {
            if (entry.ClientId == PlayerRoster.UnclaimedClientId) continue;
            Debug.Log($"{entry.PlayerId}: {entry.Username}, {entry.Team}, {entry.Points}");
        }
    }
}
```

This example logs the current participants. Replace the logging with your own
UI refresh. Do not spawn another avatar on every score-update event.

## 4. How do they change scores?

Use these calls in their own scripts while the shared session is running:

```csharp
PlayerRoster.AddLocalPoints(10);    // Add 10 to this machine's local player.
PlayerRoster.AddPoints(winnerPlayerId, 10); // Add 10 to a known roster PlayerId.
```

`winnerPlayerId` is an `int` you got from the roster, not a username or client
ID. Prefer the named-player call when the host scores remote players.
On the host, “local player” means the host's player, not whoever won.

These calls **add a delta**, not set an absolute total. If a round earned 12,
send 12 once, not the player's new lifetime total.

For a personal award plus a team award:

```csharp
PlayerRoster.SubmitLocalResult(-1, 12, GameTeam.Ghost, 5);
```

This adds 12 to the caller's seat, plus 5 to **each connected Ghost seat**.
`-1` means use the local player's ID. The team argument is explicit; the
method does not automatically choose the caller's team. If the caller is a
Ghost, that player receives 17. A team award is not a single shared team pot.

**Choose one reporting authority.** For example, the host reports each
player's round result once with `AddPoints`. Do not have every client report
the same winners or broadcast the same team award: those calls would stack.
There is no built-in duplicate-result detection.

The server applies the RPC, but the current scoring method does not validate
the sender's right to award a particular score/player/team. Server-owned data
does not mean cheat-proof scoring.

### Names, teams, and copies

For a local player's requested name/team change, use:

```csharp
PlayerIdentity.LocalSetUsername("Sam");
PlayerIdentity.LocalSwitchTeam(GameTeam.Ghost);
```

These rely on the existing owned player with `PlayerIdentity`; sending a name
before it spawns stores the local name for its spawn path. Do not assume an
early team-switch request is queued.

Changing a row from `Snapshot()` or a `PlayerInfo` value only changes your
copy. It does not update the roster. `ServerSetUsername` / `ServerSetTeam`
are server-side plumbing, not substitutes for client RPC requests.

## 5. How do results get back to the overworld?

With the **same running session**, you are updating the overworld's roster
already. There is no separate “send to overworld” command:

1. Your minigame calls the scoring API once for each award.
2. The request reaches the server and the roster replicates the new totals.
3. When the session returns to the overworld, its scoreboard reads that same
   roster.

Scene travel still needs to be implemented/coordinated separately. Keep the
connection and roster alive. An RPC is not an immediate local update: wait
until the expected scores are visible before relying on them. The API has no
round-complete acknowledgement. Do not disconnect immediately after submitting.

There is no disk/backend save here. Shutting down the session and starting
a fresh one does not restore the previous totals.

## 6. What if their minigame uses its own networking?

`Assets/Overworld/Prefabs/PlayerInfoBridge.prefab` is a scene-local data adapter:

- It has no `NetworkObject`, transport, or connection.
- When a roster becomes available, it hooks it in `LateUpdate`, copies its
  rows, and fires `PlayersChanged` when it copies again.
- Its `Players` list contains `PlayerInfo`: `PlayerId`, `Username`, `Team`,
  `Points`. **It omits `ClientId` and includes empty roster seats.**
- It does not persist itself across scenes. Keep it enabled while using it.

Once the bridge is present and has received data:

```csharp
foreach (PlayerInfo player in PlayerInfoBridge.Local.Players)
    Debug.Log($"{player.PlayerId}: {player.Username}");
```

Check `PlayerInfoBridge.Local` for null first. An initially empty list may just
mean its first roster copy has not happened. `PlayersChanged` uses a
parameterless `void Handler()`; unsubscribe when your listener is disabled.
Read the current list as well as listening for later events.

For a scene with no shared roster, their own networking code can call:

```csharp
PlayerInfoBridge.Local.Publish(receivedPlayers);
```

Here `receivedPlayers` is their received `IReadOnlyList<PlayerInfo>`.
**Only readers on this machine see that update.** Their networking must
serialize, send, receive, and publish on each machine, using Unity's main thread.
Do not pass the bridge's own `Players` list back into `Publish`: it clears its
internal list before copying the input.

The teammate must carry each `PlayerId` through their own player-spawn messages
and store it on their own avatar. The bridge cannot tell which avatar is local,
who owns it, or which rows are connected. Supply that mapping/participant list
separately; do not guess from usernames or list order.

**There is no bridge-to-roster write-back.** Calling `Publish` with higher
points does not change the overworld's scores. A later roster event can also
overwrite that local bridge list.

To use a completely separate network session and return results, the team
still needs an agreed result-transfer path and identity mapping into the
authoritative overworld session. That path is not provided by these files.
Keeping the existing session and using `PlayerRoster` avoids needing a second
network handoff; it does not remove minigame networking work.

## 7. Existing scoreboards and file ownership

- Drag `Assets/Overworld/Prefabs/MinigameScoreboardCanvas.prefab` into a
  shared-session scene for the supplied scoreboard. It reads `PlayerRoster`,
  not custom data published only to the bridge.
- The overworld scoreboard shows connected seats and reads the shared totals.
- The supplied overworld `Player.prefab` has a nameplate. A teammate's custom
  avatar does not acquire one automatically.

Shared implementation lives in `Assets/Scripts/JoelScripts/`:

| File | Responsibility |
|---|---|
| `GameSessionManager.cs` | Spawn the roster object; claim/release connected seats |
| `PlayerRoster.cs` / `PlayerRosterEntry.cs` | Authoritative roster, replication, lookup, score API |
| `PlayerIdentity.cs` / `PlayerRosterSetup.cs` | Local name/team requests and overworld controls |
| `PlayerInfo.cs` / `PlayerInfoBridge.cs` | Plain data and local read/publish adapter |
| `PlayerNameLabel.cs`, scoreboard scripts | Display roster data |

**Bottom line:** teammates can keep gameplay in their own scripts and use a
small shared API. The roster integration is reusable; arbitrary minigames,
scene travel, and separate networking are not automatically plug-and-play.
