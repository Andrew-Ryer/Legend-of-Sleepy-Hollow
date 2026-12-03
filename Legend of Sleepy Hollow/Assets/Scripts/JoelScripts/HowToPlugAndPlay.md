# Hooking Your Minigame Into The Session

Your minigame scene loads while the session started in `OverworldJ` is still running. Do not start your own NetworkManager; the shared player roster follows you into your scene.

## 1. Read the player data

Every player has a stable id, name, color, and team. Read them any time with:

```csharp
foreach (var player in PlayerRoster.Local.Snapshot())
    Debug.Log($"{player.PlayerId}: {player.Username}, color {player.ColorIndex}, team {player.Team}");
```

To find the data that belongs to one of your spawned characters, match it by its network owner instead of by name:

```csharp
var player = PlayerRoster.Local?.FindByClientId(OwnerClientId);
```

If `PlayerRoster.Local` is null there is no session, so wait or skip your round.

## 2. Give points

When your round ends, add points once per computer (not once per player per computer):

```csharp
PlayerRoster.AddLocalPoints(10);        // the player sitting at this computer
PlayerRoster.AddPoints(playerId, 10);   // any player, by their PlayerId
```

Points sync by themselves, and the overworld scoreboard and every other screen update live. You do not send anything back or call anything when returning.

A player who just joined may not be on the roster for a second or two. If the Console says `not on roster yet`, try that one award again shortly.
