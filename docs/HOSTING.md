# Hosting a server of private matches

Everything is ready but the machine: an account and what it costs are the owner's to decide (docs/PROGRESS.md, M9).

## What it needs

- One machine with Linux, Docker and an address on the internet. **[Certain]** Measured in the container of
  `deploy/compose.yaml` with 20 matches begun, two players and eight Hard bots in each: a fifth of one core and 440 MB after
  70 seconds; a tick of all twenty together took 4.5 ms at the median and 12.4 at the 99th percentile, of 33 there are, and none was dropped.
  **[Likely]** Whole matches take more of both, as the fights grow and each keeps its recording: 1 GB of memory is the least, 2 GB is comfortable.
- **UDP port 7770** open to everybody, in the provider's firewall too. Nothing else, but SSH for its owner.
- A place near the players: every 100 km is about 1 ms more, and the game feels it from 100 ms on.

## To begin

```
git clone <the repository> && cd hollow-crown
docker compose -f deploy/compose.yaml up -d --build
docker compose -f deploy/compose.yaml logs -f          # "server: private 5v5 matches, 20 at once, listening on UDP 7770"
docker ps                                              # "(healthy)" after half a minute
```

Then give the players the game with the machine's address in it, on a Windows computer with the editor:

```
bash tools/pack.sh ADDRESS                             # unity/Builds/HollowCrown-DATE.zip
```

They unpack it and start `HollowCrown.exe`; nothing else is needed. The address is in `server.txt` beside the game, one line to change
by hand. One of them opens a match and tells the others its five letters. Practice and the tutorial are played on each player's own
computer, on the server the game has in it (`OwnServer`), and so is everything when there is no `server.txt`.

## To renew it

Game and server must be the same version, in protocol and content: whoever has another is told to get the newest game. So
give out the new game together with the new server.

```
git pull && docker compose -f deploy/compose.yaml up -d --build
```

Told to stop, the server opens no more matches, closes those nobody plays yet, and **plays the others out**, for 45 minutes at
most: so long the command waits, and for so long nobody can open a match. In a hurry, tell it twice:
`docker kill -s TERM <container>`. Then the matches are broken off and their players told why.

## What it guards against, and what not

| | |
|---|---|
| One address with many connections | 12 at once (`--per-address N`), an IPv6 home counted as one address |
| One address that opens every match there is | 4 open at once, a third of that number |
| Trying codes until one fits | 10 wrong ones a minute, then a minute's wait in which a right one is refused too |
| One connection that floods | dropped when it goes on sending over 100 datagrams a second; a game sends 30 |
| Half messages that fill the memory | thrown away: no game sends a message in pieces |
| A room forgotten open | closed after 30 minutes of choosing, or 3 hours of play |
| A match that fails | closed alone, and written down in the volume `reports`, 50 at most |
| A server that hangs | Docker calls it unhealthy, but **does not start it again by itself**: look at `docker ps`. One that ends is started again |

**Not guarded:** an attack with more traffic than the machine's line carries, or from many addresses at once, stops the server. Only
the provider's own protection helps there. And who may play is not asked: anybody with the game and the address can open a match.

`--per-address 0` lifts the limits, for a school or a party behind one address.
