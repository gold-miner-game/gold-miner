# Survival scoreboard (shared by all players)

The map's **Survival** node plays `level_survival` (LevelLoader's waves). When a run ends,
`LevelLoader.RecordRun` records it with `SurvivalScoreboard.Record`, and `SurvivalScoreboardPanel` shows the board
on the left of the HUD's end card: rank, champion icon, name (champion), time survived, gold eaten.
The board is ranked by gold, then by time. The name is the player's save slot name: New Game on the main menu asks for it, and
Continue lists up to three saves (`SaveProfiles`). Nothing is typed at the end of a run.

## Online

The rows go to one shared table, so every player on every computer, including the web build, sees the same board.
The game talks to a [Supabase](https://supabase.com) project's REST API over HTTPS with `UnityWebRequest`, so
no Unity package is needed. Without the config file, or while offline, the board shows this computer's
own runs (PlayerPrefs `survival_scoreboard`) and says so in its header.

### Setup (done 2026-12-02)

The Supabase project is **gold-miner-scoreboard** (organization *gold-miner*, free plan, US East). The game reads
its address and its **publishable** key from `Assets/Resources/Online/scoreboard.json`. The table was made in the SQL
editor with:

```sql
create table public.survival_scores (
  id         text primary key,
  name       text not null check (char_length(name) between 1 and 16),
  champion   int  not null check (champion between 0 and 5),
  seconds    real not null check (seconds >= 0 and seconds < 86400),
  money      int  not null check (money >= 0 and money < 100000000),
  created_at timestamptz not null default now()
);
alter table public.survival_scores enable row level security;
create policy "read all"  on public.survival_scores for select to anon, authenticated using (true);
create policy "add a run" on public.survival_scores for insert to anon, authenticated with check (true);
grant select, insert on public.survival_scores to anon, authenticated;
```

The public can read and add rows. It can't change or delete them: that is done in the dashboard's Table Editor or SQL
editor, for example to remove a cheated score.

The publishable key is meant to be public, and it ships inside the build. Anyone who digs it out can post a
made-up score. That is fine for a class game, but a real release would need a server-side check.

## Keeping it awake

Free Supabase projects pause after about a week with no requests, and then the board shows "offline". The
GitHub Actions workflow `.github/workflows/scoreboard-keepalive.yml` reads the board on Mondays and Thursdays, so
the project never sits idle that long. It reads the address and key from `Assets/Resources/Online/scoreboard.json`,
and it fails (GitHub emails about it) if the board doesn't answer. Schedules run only from the default branch, so
the file works once it is on `main`. GitHub turns schedules off in a repository with no commits for 60 days; the
Actions tab re-enables them. If the project paused anyway: sign in to the Supabase dashboard (GitHub login) and
press Resume project, which is free. It stays resumable for about a year after pausing.
