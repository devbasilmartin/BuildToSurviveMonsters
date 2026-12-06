using System;
using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

public partial class Game
{
    readonly GameAudio _audio = new();
    public void Shutdown() => _audio.Dispose();

    VoxelWorld    _world    = null!;
    ChunkRenderer? _worldRenderer;
    Player        _player   = null!;
    DayNightCycle _dnc      = null!;
    WaveSpawner   _waves    = null!;
    Camera3D      _camera;

    const int   GunDamage = 50;
    const float GunRange  = 50f;

    bool    _gameOver          = false;
    bool    _craftingOpen      = false;
    bool    _pauseOpen            = false;
    bool    _helpOpen             = true;  // shown on startup; toggle with H
    int     _selectedRecipe       = 0;
    int     _recipeScrollOffset   = 0;
    bool    _bossKilled           = false;
    bool    _meleeKillMade        = false;
    bool    _gigantKilled         = false;
    int     _prestigeLevel        = 0;   // session-persistent: NOT reset in Restart
    float   _prestigeConfirmTimer = 0f;
    float   _prestigeBannerTimer  = 0f;
    int     _itemsCrafted         = 0;
    float   _achieveBannerTimer   = 0f;
    string  _achieveBannerMsg     = "";
    float   _turretFireInterval   = 2f;

    bool    _rainDay               = false;
    bool    _rainDaySurvived       = false;
    bool    _berserkNight          = false;
    bool    _blackoutNight         = false;
    bool    _cursedNight           = false;
    int     _ghostKills            = 0;
    float   _gorgeTimer            = 0f;  // >0 while gorge buff active
    float   _eatWindow             = 0f;  // rolling window for burst-eat tracking
    int     _eatBurst              = 0;   // foods eaten within current window
    bool    _chestOpen             = false;
    Vector3Int _openChestPos;
    int     _chestPanel            = 0;   // 0=chest contents, 1=player inventory
    int     _chestCursor           = 0;
    readonly ChestStorage _chests = new();
    float   _shakeTimer            = 0f;
    float   _shakeIntensity        = 0f;
    int     _meleeCombo            = 0;
    int     _maxComboNight         = 0;
    float   _meleeComboTimer       = 0f;
    float   _poisonAccum           = 0f;
    float   _lightningTimer        = 20f;
    float   _lightningFlashTimer   = 0f;
    Vector3 _lightningPos;
    bool    _invincibilityCompleted = false;

    struct Achievement { public string Name; public string Description; public bool Unlocked; }
    Achievement[] _achievements = null!;

    struct RunScore { public int Nights, Kills; public float PlayTime; }
    readonly System.Collections.Generic.List<RunScore> _topScores = new();
    float   _timePlayed        = 0f;
    public  bool ShouldQuit    = false;
    float   _gunRecoil         = 0f;
    float   _meleeSwing        = 0f;
    float   _meleeCooldown     = 0f;
    float   _starvationTimer   = 0f;
    int     _killCount         = 0;
    int     _deathCount        = 0;
    bool    _nightCleared      = false;
    float   _nightStartDelay   = 0f;
    float   _clearBannerTimer  = 0f;
    float   _bossWarningTimer  = 0f;
    float   _invincibleTimer   = 0f;
    float   _spikeTimer        = 0f;
    float   _levelUpTimer      = 0f;
    string  _levelUpMsg        = "";
    float   _waveBannerTimer   = 0f;
    string  _waveBannerMsg     = "";
    float   _healAccum         = 0f;
    float   _explosionTimer    = 0f;
    Vector3 _explosionPos;
    bool    _fogNight          = false;
    float   _daySummaryTimer   = 0f;
    float   _turretTimer       = 0f;
    float   _turretFlashTimer  = 0f;
    float   _shamanHealTimer   = 0f;
    Vector3 _turretFlashPos;
    int     _nightKills        = 0;
    int     _xpBeforeNight     = 0;
    bool    _lastNightCleared  = false;
    Vector3 _spawnPos;

    static readonly int[] LevelThresholds = { 50, 150, 300, 500, 750, 1100, 1500, 2000 };

    readonly Random _rng       = new();

    struct Bullet { public Vector3 Pos; public Vector3 Dir; public float Life; }
    readonly System.Collections.Generic.List<Bullet> _bullets = new();

    public void Init()
    {
        // World
        _world = new VoxelWorld(chunksX: 12, chunksY: 2, chunksZ: 12);
        WorldGenerator.Generate(_world, seed: Environment.TickCount);
        _worldRenderer?.Dispose();   // restart: free the previous world's GPU meshes
        _worldRenderer = new ChunkRenderer(_world);

        // Find spawn — stand on surface at world center
        int cx = _world.SizeX / 2, cz = _world.SizeZ / 2;
        float spawnY = 0;
        for (int y = _world.SizeY - 1; y >= 0; y--)
            if (_world.IsSolid(cx, y, cz)) { spawnY = y + 1f; break; }

        _spawnPos = new Vector3(cx, spawnY, cz);
        _player = new Player(_world, _spawnPos);

        _achievements = new Achievement[]
        {
            new() { Name="First Blood",      Description="Kill your first zombie" },
            new() { Name="Night Owl",        Description="Survive one full night" },
            new() { Name="Warlord",          Description="Kill 50 zombies" },
            new() { Name="Iron Will",        Description="Survive 5 nights" },
            new() { Name="Blacksmith",       Description="Craft 5 items" },
            new() { Name="Boss Hunter",      Description="Kill a boss zombie" },
            new() { Name="Melee Master",     Description="Kill a zombie with melee" },
            new() { Name="Decade Survivor",  Description="Survive 10 nights" },
            new() { Name="Fully Levelled",   Description="Reach Level 5" },
            new() { Name="Weathered",        Description="Survive a rainy day" },
            new() { Name="Architect",        Description="Place 10 building blocks" },
            new() { Name="Hoarder",          Description="Hold 50+ ammo at once" },
            new() { Name="Untouchable",      Description="Survive a full respawn invincibility" },
            new() { Name="Combo King",       Description="Reach x10 melee combo in one night" },
            new() { Name="Gigant Slayer",    Description="Kill a Gigant zombie" },
            new() { Name="Ghost Hunter",     Description="Kill 10 ghost zombies" },
        };

        // Day/night
        _dnc = new DayNightCycle();
        _dnc.OnNightStart += () => {
            _audio.Play(SoundId.ZombieGroan);
            _nightCleared     = false;
            _nightStartDelay  = 2f;
            _fogNight         = _rng.Next(10) < 3;
            _blackoutNight    = _rng.Next(10) == 0; // 10% blackout
            _nightKills       = 0;
            _maxComboNight    = 0;
            _xpBeforeNight    = _player.XP;
            if (_rainDay) _rainDaySurvived = true;
            _rainDay           = false;
            _player.SlowFactor = 1f;
            if (_dnc.NightCount >= 5) _bossWarningTimer = 5f;
            var (s, r, a, c, b) = _waves.GetWavePreview(_dnc.NightCount);
            _waveBannerMsg = $"Night {_dnc.NightCount}:  {s} zombies";
            if (r > 0) _waveBannerMsg += $"  +  {r} runners";
            if (a > 0) _waveBannerMsg += $"  +  {a} armoured";
            if (c > 0) _waveBannerMsg += $"  +  {c} crawlers";
            if (b)     _waveBannerMsg += "  +  BOSS!";
            if (_fogNight)      _waveBannerMsg += "   [FOG]";
            if (_blackoutNight) _waveBannerMsg += "   [BLACKOUT!]";
            _berserkNight = _rng.Next(8) == 0;
            if (_rng.Next(5) == 0) { _waves.ForceExtraSpawn(); _waveBannerMsg += "   [DOUBLE WAVE!]"; }
            if (_berserkNight) _waveBannerMsg += "   [BERSERK!]";
            // Cursed Night (~8% chance, night 3+): each zombie independently rolls RABID/ENRAGED/SPECTRAL
            _cursedNight = _dnc.NightCount >= 3 && _rng.Next(12) == 0;
            if (_cursedNight)
                _waveBannerMsg += "   [CURSED:MIXED!]";
            // Check for gigant/boomer in wave
            bool hasGigant = false, hasBoomer = false;
            foreach (var z in _waves.Active) { if (z.IsGigant) hasGigant = true; if (z.IsBoomer) hasBoomer = true; }
            if (hasGigant) _waveBannerMsg += "   [GIGANT!]";
            if (hasBoomer) _waveBannerMsg += "   [BOOMERS!]";
            _waveBannerTimer = 4f;
        };
        _dnc.OnDayStart += () => {
            if (_dnc.NightCount > 0)
            {
                _lastNightCleared = _nightCleared;
                _daySummaryTimer  = 6f;
            }
            _nightCleared  = false;
            _fogNight      = false;
            _berserkNight  = false;
            _blackoutNight = false;
            _cursedNight   = false;
            _rainDay      = _rng.Next(5) == 0;
            _player.SlowFactor = _rainDay ? 0.75f : 1f;
            if (_rainDay) _lightningTimer = 15f + _rng.Next(16); // 15-30s to first strike
        };

        // Enemies
        _waves = new WaveSpawner(_world, _dnc);
        // Subscribe AFTER WaveSpawner so this fires after SpawnWave populates Active
        _dnc.OnNightStart += ApplyNightModifiers;

        // Overhead isometric camera — follows player, angle fixed
        _camera = new Camera3D(
            _player.EyePos,
            _player.EyePos + _player.Forward,
            Vector3.UnitY, 70f, CameraProjection.Perspective);

        DisableCursor();
    }

    public void Update(float dt)
    {
        if (_gameOver)
        {
            if (IsKeyPressed(KeyboardKey.R)) Restart();
            return;
        }

        // Help / how-to-play screen — freezes the game while open
        if (_helpOpen)
        {
            if (IsKeyPressed(KeyboardKey.Space) || IsKeyPressed(KeyboardKey.Enter)
                || IsKeyPressed(KeyboardKey.KpEnter) || IsKeyPressed(KeyboardKey.H))
                _helpOpen = false;
            return;
        }

        // Fast-forward day (T key, debug)
        _dnc.SetFastForward(IsKeyDown(KeyboardKey.T));
        _dnc.Update(dt);

        _player.Update(dt);

        _waves.Update(dt, _player);
        foreach (var bp in _waves.BoomPositions) BoomExplosion(bp);

        // Hunger / Thirst drain — faster at night, faster while sprinting
        float drainMult = _dnc.Phase == DayPhase.Night ? 1.5f : 1f;
        if (_player.Sprinting) drainMult *= 1.5f;
        _player.Hunger = Math.Max(0f, _player.Hunger - 0.22f * drainMult * dt);
        _player.Thirst = Math.Max(0f, _player.Thirst - 0.38f * drainMult * dt);

        if (_player.Hunger <= 0 || _player.Thirst <= 0)
        {
            _starvationTimer += dt;
            if (_starvationTimer >= 3f) { _starvationTimer = 0f; _player.TakeDamage(3); }
        }
        else _starvationTimer = 0f;

        // Campfire: restore hunger + thirst when nearby (rain suppresses it)
        if (!_rainDay && NearCampfire())
        {
            _player.Hunger = Math.Min(100f, _player.Hunger + 4f * dt);
            _player.Thirst = Math.Min(100f, _player.Thirst + 2.5f * dt);
        }

        // Rain slowly refills thirst
        if (_rainDay && _dnc.Phase != DayPhase.Night)
            _player.Thirst = Math.Min(100f, _player.Thirst + 0.5f * dt);

        // Poison DOT
        if (_player.PoisonTimer > 0)
        {
            _player.PoisonTimer -= dt;
            _poisonAccum += 4f * dt;
            if (_poisonAccum >= 1f)
            {
                int pd = (int)_poisonAccum;
                _player.TakeDamage(pd);
                _poisonAccum -= pd;
            }
        }

        // Melee combo decay
        if (_meleeComboTimer > 0) { _meleeComboTimer -= dt; if (_meleeComboTimer <= 0) _meleeCombo = 0; }
        // Shake decay
        if (_shakeTimer > 0) _shakeTimer -= dt;

        // Lightning strikes during storms
        UpdateLightning(dt);

        // Night clear bonus
        if (_nightStartDelay > 0) _nightStartDelay -= dt;
        if (_dnc.Phase == DayPhase.Night && !_nightCleared
            && _nightStartDelay <= 0 && _waves.Active.Count == 0)
        {
            _nightCleared     = true;
            _clearBannerTimer = 4f;
            _player.Ammo += 15;
            _player.Inventory.Add(11, 3);
        }
        if (_clearBannerTimer > 0) _clearBannerTimer -= dt;

        // F = eat food (bonus heal when eating at 90+ hunger — overfed; 5 rapid eats = gorge buff)
        if (IsKeyPressed(KeyboardKey.F))
        {
            if (_player.Inventory.TryTake(11, 1))
            {
                bool overfed = _player.Hunger >= 90f;
                _player.Hunger = Math.Min(100f, _player.Hunger + 45f);
                _player.Thirst = Math.Min(100f, _player.Thirst + 20f);
                if (overfed)
                    _player.HP = Math.Min(_player.MaxHP, _player.HP + 15);
                // Gorge: 5 foods within 4s → 8s extended melee range
                if (_eatWindow <= 0f) _eatBurst = 0;
                _eatBurst++;
                _eatWindow = 4f;
                if (_eatBurst >= 5) { _gorgeTimer = 8f; _eatBurst = 0; }
            }
        }

        _timePlayed += dt;

        // Escape: close crafting or toggle pause
        if (IsKeyPressed(KeyboardKey.Escape))
        {
            if (_craftingOpen) { _craftingOpen = false; _selectedRecipe = 0; }
            else               { _pauseOpen = !_pauseOpen; }
        }

        // H: reopen the help / how-to-play screen anytime
        if (IsKeyPressed(KeyboardKey.H) && !_craftingOpen) { _helpOpen = true; return; }

        if (_pauseOpen)
        {
            if (IsKeyPressed(KeyboardKey.Q)) ShouldQuit = true;
            if (IsKeyPressed(KeyboardKey.R)) Restart();
            return;
        }

        // E: open loot crate > chest > crafting table
        bool nearTable = NearCraftingTable();
        Vector3Int? nearCrate = FindNearbyCrate();
        Vector3Int? nearChest = FindNearbyChest();
        if (IsKeyPressed(KeyboardKey.E))
        {
            if (nearCrate.HasValue)
                OpenCrate(nearCrate.Value);
            else if (_chestOpen)
                _chestOpen = false;
            else if (nearChest.HasValue)
            {
                _openChestPos = nearChest.Value;
                _chestOpen    = true;
                _chestPanel   = 0;
                _chestCursor  = 0;
                _craftingOpen = false;
            }
            else if (nearTable || _craftingOpen)
            {
                _craftingOpen = !_craftingOpen;
                if (_craftingOpen) _chestOpen = false;
            }
        }

        // Chest UI input
        if (_chestOpen)
        {
            float chestDist = Vector3.Distance(_player.Position,
                new Vector3(_openChestPos.X + 0.5f, _openChestPos.Y, _openChestPos.Z + 0.5f));
            if (chestDist > 4.5f)
                _chestOpen = false;
            else
            {
                if (IsKeyPressed(KeyboardKey.Escape)) { _chestOpen = false; }
                else
                {
                    var ci     = GetChestItems();
                    var pi     = GetPlayerItems();
                    int maxIdx = Math.Max(0, (_chestPanel == 0 ? ci.Count : pi.Count) - 1);
                    if (IsKeyPressed(KeyboardKey.Left) || IsKeyPressed(KeyboardKey.Right))
                    { _chestPanel = 1 - _chestPanel; _chestCursor = 0; }
                    if (IsKeyPressed(KeyboardKey.Up))   _chestCursor = Math.Max(0, _chestCursor - 1);
                    if (IsKeyPressed(KeyboardKey.Down)) _chestCursor = Math.Min(maxIdx, _chestCursor + 1);
                    if (IsKeyPressed(KeyboardKey.Enter) || IsKeyPressed(KeyboardKey.KpEnter)) TransferItem();
                }
            }
            return;
        }

        // Craft: arrow-key navigation + Enter; number keys 1-9 for visible rows
        if (_craftingOpen)
        {
            const int Visible = 10;
            if (IsKeyPressed(KeyboardKey.Up))
            {
                _selectedRecipe = (_selectedRecipe - 1 + Crafting.Recipes.Length) % Crafting.Recipes.Length;
                if (_selectedRecipe < _recipeScrollOffset) _recipeScrollOffset = _selectedRecipe;
                if (_selectedRecipe >= _recipeScrollOffset + Visible) _recipeScrollOffset = _selectedRecipe - Visible + 1;
            }
            if (IsKeyPressed(KeyboardKey.Down))
            {
                _selectedRecipe = (_selectedRecipe + 1) % Crafting.Recipes.Length;
                if (_selectedRecipe < _recipeScrollOffset) _recipeScrollOffset = _selectedRecipe;
                if (_selectedRecipe >= _recipeScrollOffset + Visible) _recipeScrollOffset = _selectedRecipe - Visible + 1;
            }
            if (IsKeyPressed(KeyboardKey.Enter) || IsKeyPressed(KeyboardKey.KpEnter))
                TryCraft(_selectedRecipe);
            for (int i = 0; i < Math.Min(9, Visible); i++)
            {
                if (IsKeyPressed(KeyboardKey.One + i))
                {
                    int absIdx = _recipeScrollOffset + i;
                    if (absIdx < Crafting.Recipes.Length) { _selectedRecipe = absIdx; TryCraft(absIdx); }
                }
            }
            return;
        }

        // Prestige (P key when max level)
        if (_prestigeConfirmTimer > 0) _prestigeConfirmTimer -= dt;
        if (_prestigeBannerTimer  > 0) _prestigeBannerTimer  -= dt;
        if (IsKeyPressed(KeyboardKey.P) && _player.Level >= LevelThresholds.Length)
        {
            if (_prestigeConfirmTimer > 0)
            {
                // Confirmed
                _prestigeLevel++;
                _player.Level = 0;
                _player.XP    = 0;
                _prestigeConfirmTimer = 0f;
                _prestigeBannerTimer  = 4f;
            }
            else
            {
                _prestigeConfirmTimer = 3f; // 3 seconds to confirm
            }
        }

        // Q = throw explosive
        if (IsKeyPressed(KeyboardKey.Q)) ThrowExplosive();
        if (_explosionTimer > 0) _explosionTimer -= dt;

        // Left-click shoots / swings depending on weapon
        if (_player.IsGunSelected && IsMouseButtonPressed(MouseButton.Left)) Shoot();

        _meleeCooldown = Math.Max(0f, _meleeCooldown - dt);
        if (_player.IsMeleeSelected && IsMouseButtonPressed(MouseButton.Left) && _meleeCooldown <= 0f)
            MeleeAttack();

        _gunRecoil  = Math.Max(0f, _gunRecoil  - dt * 8f);
        _meleeSwing = Math.Max(0f, _meleeSwing - dt * 6f);
        UpdateBullets(dt);

        // Spike traps: damage zombies standing on them every 0.5s
        _spikeTimer += dt;
        if (_spikeTimer >= 0.5f) { _spikeTimer = 0f; UpdateSpikeTraps(); }

        // Shaman aura: heal nearby zombies 1 HP every 0.2s (= 5 HP/s)
        _shamanHealTimer += dt;
        if (_shamanHealTimer >= 0.2f)
        {
            _shamanHealTimer = 0f;
            foreach (var shaman in _waves.Active)
            {
                if (!shaman.IsShaman || shaman.IsDead) continue;
                foreach (var z in _waves.Active)
                {
                    if (z.IsDead || z == shaman) continue;
                    if (Vector3.Distance(shaman.Position, z.Position) < 4f)
                        z.HP = Math.Min(z.MaxHP, z.HP + 1);
                }
            }
        }

        // Invincibility countdown
        if (_invincibleTimer > 0)
        {
            _invincibleTimer -= dt;
            if (_invincibleTimer <= 0)
            {
                _player.Invincible = false;
                if (_player.HP > 0) _invincibilityCompleted = true; // achievement
            }
        }

        // Boss warning timer
        if (_bossWarningTimer > 0) _bossWarningTimer -= dt;

        // Level-up banner timer
        if (_levelUpTimer > 0) _levelUpTimer -= dt;

        // Turret auto-fire
        _turretTimer += dt;
        if (_turretTimer >= _turretFireInterval) { _turretTimer = 0f; UpdateTurrets(); }
        if (_turretFlashTimer > 0) _turretFlashTimer -= dt;

        // Achievement checks
        if (_achieveBannerTimer > 0) _achieveBannerTimer -= dt;
        CheckAchievements();

        // Wave preview banner timer
        if (_waveBannerTimer > 0) _waveBannerTimer -= dt;
        if (_eatWindow  > 0) _eatWindow  -= dt;
        if (_gorgeTimer > 0) _gorgeTimer -= dt;

        // Day summary timer
        if (_daySummaryTimer > 0)
        {
            _daySummaryTimer -= dt;
            if (IsKeyPressed(KeyboardKey.Space) || IsKeyPressed(KeyboardKey.Enter))
                _daySummaryTimer = 0f;
        }

        // Passive healing from Healing Amulet
        if (_player.HealRate > 0 && _player.HP > 0 && _player.HP < _player.MaxHP)
        {
            _healAccum += _player.HealRate * dt;
            if (_healAccum >= 1f)
            {
                int heal = (int)_healAccum;
                _player.HP = Math.Min(_player.MaxHP, _player.HP + heal);
                _healAccum -= heal;
            }
        }

        // Minimap refresh
        _mmAge += dt;
        if (_mmAge >= 1f) { _mmAge = 0f; _mmDirty = true; }

        // Respawn instead of game-over
        if (_player.IsDead) DoRespawn();
    }

    void DoRespawn()
    {
        _player.Respawn(_spawnPos);
        _player.PoisonTimer = 0f;   // bug fix: clear poison on respawn
        _invincibleTimer    = 8f;
        _starvationTimer    = 0f;
        _poisonAccum        = 0f;
        _craftingOpen       = false;
        _bullets.Clear();
        _deathCount++;
    }

    void ApplyNightModifiers()
    {
        foreach (var z in _waves.Active)
        {
            if (_berserkNight) z.SpeedMult = 2f;
            if (_cursedNight)
            {
                // Each zombie independently rolls its curse variant
                switch (_rng.Next(3))
                {
                    case 0: z.SpeedMult       *= 1.5f; break; // RABID: faster
                    case 1: z.DamageMultiplier = 2f;   break; // ENRAGED: double melee damage
                    default: z.BulletResistance = 0.5f; break; // SPECTRAL: half bullet damage
                }
            }
        }
    }

    void UpdateTurrets()
    {
        var pv = VoxelWorld.WorldToVoxel(_player.Position);
        for (int dx = -20; dx <= 20; dx++)
        for (int dy = -2;  dy <= 6;  dy++)
        for (int dz = -20; dz <= 20; dz++)
        {
            int tx = pv.X+dx, ty = pv.Y+dy, tz = pv.Z+dz;
            if (_world.GetVoxel(tx, ty, tz) != 20) continue;
            var tPos = new Vector3(tx+0.5f, ty+1.5f, tz+0.5f);

            // Find nearest zombie within 8 units
            Zombie? target = null;
            float minDist = 8f;
            foreach (var z in _waves.Active)
            {
                if (z.IsDead || z.IsGhost) continue; // turrets can't target ghosts
                float d = Vector3.Distance(tPos, z.Position + new Vector3(0, 1f, 0));
                if (d < minDist) { minDist = d; target = z; }
            }

            if (target != null)
            {
                bool wasDead = target.IsDead;
                int tDmg = target.IsArmoured ? 5 : 20; // weak vs armour
                target.TakeDamage(tDmg);
                if (target.IsDead && !wasDead) AwardKill(target);
                _turretFlashPos   = tPos;
                _turretFlashTimer = 0.15f;
            }
        }
    }

    void ThrowExplosive()
    {
        if (_player.Explosives <= 0) return;
        _player.Explosives--;

        // Land at crosshair hit point or max range ahead
        Vector3 target;
        if (_world.Raycast(_player.EyePos, _player.Forward, 20f, out var hit, out _))
            target = new Vector3(hit.X + 0.5f, hit.Y + 0.5f, hit.Z + 0.5f);
        else
            target = _player.EyePos + _player.Forward * 15f;

        _explosionPos   = target;
        _explosionTimer = 0.5f;
        _audio.Play(SoundId.Explosion);

        // Destroy nearby natural voxels (not walls, fixtures, or water)
        var ep = VoxelWorld.WorldToVoxel(target);
        for (int dx = -2; dx <= 2; dx++)
        for (int dy = -1; dy <= 2; dy++)
        for (int dz = -2; dz <= 2; dz++)
        {
            int vx = ep.X+dx, vy = ep.Y+dy, vz = ep.Z+dz;
            float vd = Vector3.Distance(target, new Vector3(vx+0.5f, vy+0.5f, vz+0.5f));
            if (vd > 2.5f) continue;
            byte b = _world.GetVoxel(vx, vy, vz);
            if (b == 1 || b == 2 || b == 3 || b == 6 || b == 18) // dirt, stone, wood, leaves, sand
                _world.SetVoxel(vx, vy, vz, 0);
        }

        // AoE damage with falloff
        const float Radius = 3.5f;
        foreach (var z in _waves.Active)
        {
            if (z.IsDead) continue;
            float dist = Vector3.Distance(target, z.Position + new Vector3(0, 1f, 0));
            if (dist >= Radius) continue;
            bool wasDead = z.IsDead;
            z.TakeDamage((int)(220f * (1f - dist / Radius)));
            if (z.IsDead && !wasDead) AwardKill(z);
        }
    }

    void BoomExplosion(Vector3 pos)
    {
        _explosionPos   = pos + new Vector3(0, 0.7f, 0);
        _explosionTimer = 0.5f;
        _audio.Play(SoundId.Explosion);

        const float Radius = 3.0f;
        float pd = Vector3.Distance(_player.Position, pos);
        if (pd < Radius)
            _player.TakeDamage((int)(150f * (1f - pd / Radius)));

        foreach (var z in _waves.Active)
        {
            if (z.IsDead) continue;
            float zd = Vector3.Distance(pos, z.Position);
            if (zd >= Radius) continue;
            bool wasDead = z.IsDead;
            z.TakeDamage((int)(200f * (1f - zd / Radius)));
            if (z.IsDead && !wasDead) AwardKill(z);
        }
    }

    void UpdateSpikeTraps()
    {
        foreach (var z in _waves.Active)
        {
            if (z.IsDead || z.IsGhost) continue; // ghosts phase over spikes too
            var vox = VoxelWorld.WorldToVoxel(z.Position);
            if (_world.GetVoxel(vox.X, vox.Y, vox.Z) == 17)
            {
                bool wasDead = z.IsDead;
                z.TakeDamage(15);
                if (z.IsDead && !wasDead) AwardKill(z);
            }
        }
    }

    void Shoot()
    {
        if (_player.Ammo <= 0) return;
        _player.Ammo--;
        _audio.Play(SoundId.Gunshot);
        _gunRecoil = 1f;
        _bullets.Add(new Bullet {
            Pos  = _player.EyePos + _player.Forward * 0.6f,
            Dir  = _player.Forward,
            Life = GunRange / 40f
        });
    }

    void MeleeAttack()
    {
        byte wid  = _player.HotbarBlocks[_player.SelectedSlot].blockId;
        int  dmg  = (int)((wid == 247 ? 270 : wid == 248 ? 200 : wid == 252 ? 150 : wid == 254 ? 80 : 35)
                         * _player.MeleeDamageMultiplier)
                  + _prestigeLevel * 10;
        float cd  = wid == 247 ? 0.3f : wid == 248 ? 0.35f : wid == 252 ? 0.4f : wid == 254 ? 0.5f : 0.6f;
        _meleeCooldown = cd;
        _meleeSwing    = 1f;
        _audio.Play(SoundId.Melee);

        Vector3 fwd2D = new(_player.Forward.X, 0, _player.Forward.Z);
        if (fwd2D.LengthSquared() > 0) fwd2D = Vector3.Normalize(fwd2D);

        foreach (var z in _waves.Active)
        {
            if (z.IsDead) continue;
            float dist = Vector3.Distance(_player.Position, z.Position);
            if (dist > (_gorgeTimer > 0 ? 3.5f : 2.2f)) continue;
            Vector3 toZ = Vector3.Normalize(z.Position - _player.Position);
            toZ = new Vector3(toZ.X, 0, toZ.Z);
            if (toZ.LengthSquared() > 0 && Vector3.Dot(fwd2D, Vector3.Normalize(toZ)) > 0.3f)
            {
                bool wasDead = z.IsDead;
                float comboMult = 1f + Math.Min(3f, 0.15f * Math.Max(0, _meleeCombo - 1)); // cap at 4×
                int meleeDmg = (int)((z.IsArmoured ? dmg * 2 : dmg) * comboMult);
                z.TakeDamage(meleeDmg);
                if (z.IsDead && !wasDead) AwardKill(z, fromMelee: true);
                _meleeCombo++;
                _meleeComboTimer = 1.5f;
                _maxComboNight   = Math.Max(_maxComboNight, _meleeCombo);
                if (_meleeCombo >= 5) // screen shake on x5+ combo
                {
                    _shakeTimer     = 0.2f;
                    _shakeIntensity = Math.Min(2f, (_meleeCombo - 4) * 0.4f);
                }
            }
        }
    }

    void AwardKill(Zombie z, bool fromMelee = false)
    {
        _killCount++;
        _nightKills++;
        _player.Ammo += _rng.Next(1, 4);
        if (z.IsBoss)        _bossKilled    = true;
        if (fromMelee)       _meleeKillMade = true;
        if (z.IsGhost)       _ghostKills++;
        if (z.IsGigant)
        {
            _gigantKilled = true;
            _player.Ammo += 10;
            _player.Inventory.Add(8, 10);
            _player.Inventory.Add(11, 10);
        }
        else if (z.IsBoss)
        {
            _player.Ammo += 5;
            _player.Inventory.Add(8, 5);
        }
        _player.XP += z.XPReward;
        CheckLevelUp();

        // 15% loot drop: iron or food
        if (_rng.Next(100) < 15)
        {
            if (_rng.Next(2) == 0)
            {
                _player.Inventory.Add(8, _rng.Next(1, 3));
            }
            else
            {
                _player.Inventory.Add(11, 1);
            }
        }
    }

    void CheckAchievements()
    {
        if (_achievements == null) return;
        bool isDay = _dnc.Phase != DayPhase.Night;
        UnlockAch(0, _killCount >= 1);
        UnlockAch(1, _dnc.NightCount >= 1 && isDay);
        UnlockAch(2, _killCount >= 50);
        UnlockAch(3, _dnc.NightCount >= 5 && isDay);
        UnlockAch(4, _itemsCrafted >= 5);
        UnlockAch(5, _bossKilled);
        UnlockAch(6, _meleeKillMade);
        UnlockAch(7, _dnc.NightCount >= 10 && isDay);
        UnlockAch(8,  _player.Level >= 5);
        UnlockAch(9,  _rainDaySurvived);
        UnlockAch(10, _player.BlocksPlaced >= 10);
        UnlockAch(11, _player.Ammo >= 50);
        UnlockAch(12, _invincibilityCompleted);
        UnlockAch(13, _maxComboNight >= 10);
        UnlockAch(14, _gigantKilled);
        UnlockAch(15, _ghostKills >= 10);
    }

    void UnlockAch(int idx, bool condition)
    {
        if (!condition || _achievements[idx].Unlocked) return;
        _achievements[idx].Unlocked = true;
        _achieveBannerMsg   = $"Achievement: {_achievements[idx].Name}!";
        _achieveBannerTimer = 3f;
    }

    void CheckLevelUp()
    {
        if (_player.Level >= LevelThresholds.Length) return;
        if (_player.XP < LevelThresholds[_player.Level]) return;
        _player.Level++;
        if (_player.Level % 2 == 0)
        {
            // Even levels: speed boost
            _player.SpeedBonus += 0.4f;
            _levelUpMsg = $"LEVEL UP!  Level {_player.Level}  +Speed";
        }
        else
        {
            // Odd levels: max HP boost
            _player.MaxHP += 15;
            _player.HP = Math.Min(_player.HP + 15, _player.MaxHP);
            _levelUpMsg = $"LEVEL UP!  Level {_player.Level}  +15 Max HP";
        }
        _levelUpTimer = 3f;
        CheckLevelUp(); // recurse for multi-threshold boss kills
    }

    void UpdateBullets(float dt)
    {
        const float Speed = 40f;
        for (int i = _bullets.Count - 1; i >= 0; i--)
        {
            var b = _bullets[i];
            b.Pos  += b.Dir * Speed * dt;
            b.Life -= dt;

            bool dead = b.Life <= 0;

            // Hit solid voxel?
            var vox = VoxelWorld.WorldToVoxel(b.Pos);
            if (_world.IsSolid(vox.X, vox.Y, vox.Z)) dead = true;

            // Hit zombie? Check body + head as separate spheres (boss has larger spheres)
            if (!dead)
            {
                foreach (var z in _waves.Active)
                {
                    if (z.IsDead) continue;
                    if (z.IsGhost) continue; // ghosts are immune to bullets
                    bool hitBody, hitHead;
                    if (z.IsGigant)
                    {
                        hitBody = Vector3.Distance(b.Pos, z.Position + new Vector3(0, 3.0f, 0)) < 2.5f;
                        hitHead = Vector3.Distance(b.Pos, z.Position + new Vector3(0, 6.9f, 0)) < 1.0f;
                    }
                    else if (z.IsBoss)
                    {
                        hitBody = Vector3.Distance(b.Pos, z.Position + new Vector3(0, 1.5f, 0)) < 1.0f;
                        hitHead = Vector3.Distance(b.Pos, z.Position + new Vector3(0, 3.5f, 0)) < 0.55f;
                    }
                    else if (z.IsCrawler)
                    {
                        hitBody = Vector3.Distance(b.Pos, z.Position + new Vector3(0, 0.2f, 0)) < 0.28f;
                        hitHead = false;
                    }
                    else if (z.IsShaman)
                    {
                        hitBody = Vector3.Distance(b.Pos, z.Position + new Vector3(0, 1.2f, 0)) < 0.4f;
                        hitHead = Vector3.Distance(b.Pos, z.Position + new Vector3(0, 2.4f, 0)) < 0.22f;
                    }
                    else
                    {
                        hitBody = Vector3.Distance(b.Pos, z.Position + new Vector3(0, 0.75f, 0)) < 0.55f;
                        hitHead = Vector3.Distance(b.Pos, z.Position + new Vector3(0, 1.85f, 0)) < 0.3f;
                    }
                    if (hitBody || hitHead)
                    {
                        bool wasDead = z.IsDead;
                        int bulletDmg = (int)(((z.IsArmoured ? GunDamage / 4 : GunDamage) + _prestigeLevel * 10) * z.BulletResistance);
                        z.TakeDamage(bulletDmg);
                        if (z.IsDead && !wasDead) { AwardKill(z); }
                        dead = true;
                        break;
                    }
                }
            }

            if (dead) _bullets.RemoveAt(i);
            else       _bullets[i] = b;
        }
    }

    bool NearCraftingTable()
    {
        var v = VoxelWorld.WorldToVoxel(_player.Position);
        for (int dx = -3; dx <= 3; dx++)
        for (int dy = -1; dy <= 3; dy++)
        for (int dz = -3; dz <= 3; dz++)
            if (_world.GetVoxel(v.X+dx, v.Y+dy, v.Z+dz) == 9) return true;
        return false;
    }

    Vector3Int? FindNearbyCrate()
    {
        var v = VoxelWorld.WorldToVoxel(_player.Position);
        for (int dx = -2; dx <= 2; dx++)
        for (int dy = -1; dy <= 2; dy++)
        for (int dz = -2; dz <= 2; dz++)
        {
            int cx = v.X+dx, cy = v.Y+dy, cz = v.Z+dz;
            byte b = _world.GetVoxel(cx, cy, cz);
            if (b == 10 || b == 14 || b == 15)
                return new Vector3Int(cx, cy, cz);
        }
        return null;
    }

    bool NearCampfire()
    {
        var v = VoxelWorld.WorldToVoxel(_player.Position);
        for (int dx = -3; dx <= 3; dx++)
        for (int dy = -1; dy <= 3; dy++)
        for (int dz = -3; dz <= 3; dz++)
            if (_world.GetVoxel(v.X+dx, v.Y+dy, v.Z+dz) == 13) return true;
        return false;
    }

    Vector3Int? FindNearbyChest()
    {
        var v = VoxelWorld.WorldToVoxel(_player.Position);
        for (int dx = -2; dx <= 2; dx++)
        for (int dy = -1; dy <= 2; dy++)
        for (int dz = -2; dz <= 2; dz++)
        {
            int cx = v.X+dx, cy = v.Y+dy, cz = v.Z+dz;
            if (_world.GetVoxel(cx, cy, cz) == 21)
                return new Vector3Int(cx, cy, cz);
        }
        return null;
    }

    System.Collections.Generic.List<(byte id, int count)> GetChestItems() =>
        _chests.At(_openChestPos).SortedItems();

    System.Collections.Generic.List<(byte id, int count)> GetPlayerItems() =>
        _player.Inventory.SortedItems();

    // Moves the selected stack between the open chest and the player's pack.
    void TransferItem()
    {
        var chest = _chests.At(_openChestPos);
        bool fromChest = _chestPanel == 0;
        var items = fromChest ? GetChestItems() : GetPlayerItems();
        if (items.Count == 0 || _chestCursor >= items.Count) return;

        byte id = items[_chestCursor].id;
        if (fromChest) ChestStorage.MoveStack(chest, _player.Inventory, id);
        else           ChestStorage.MoveStack(_player.Inventory, chest, id);

        int left = (fromChest ? GetChestItems() : GetPlayerItems()).Count;
        _chestCursor = Math.Min(_chestCursor, Math.Max(0, left - 1));
    }

    void OpenCrate(Vector3Int pos)
    {
        byte crateType = _world.GetVoxel(pos.X, pos.Y, pos.Z);
        _world.SetVoxel(pos.X, pos.Y, pos.Z, 0);

        switch (crateType)
        {
            case 10: // Food Crate
                _player.Inventory.Add(11, _rng.Next(4, 9));
                break;
            case 14: // Ammo Crate
                _player.Ammo += _rng.Next(10, 21);
                break;
            case 15: // Supply Crate
                _player.Inventory.Add(11, _rng.Next(2, 5));
                _player.Ammo += _rng.Next(5, 11);
                _player.Inventory.Add(8, _rng.Next(1, 4));
                break;
        }
    }

    void TryCraft(int index)
    {
        var r = Crafting.Recipes[index];
        if (!Crafting.TryCraft(r, _player)) return;
        _itemsCrafted++;

        // The two recipes whose effect lives outside the player
        if (r.OutputId == Crafting.TurretUpgrade)
            _turretFireInterval = Math.Max(0.5f, _turretFireInterval - 0.5f);
        else if (r.OutputId == Crafting.Antidote)
            _poisonAccum = 0f;
    }

    void UpdateLightning(float dt)
    {
        if (!_rainDay || _dnc.Phase == DayPhase.Night) return;
        if (_lightningFlashTimer > 0) _lightningFlashTimer -= dt;
        _lightningTimer -= dt;
        if (_lightningTimer > 0) return;
        _lightningTimer = 15f + _rng.Next(16); // 15-30s until next

        // Find nearest zombie within 12 units
        Zombie? target = null;
        float minD = 12f;
        foreach (var z in _waves.Active)
        {
            if (z.IsDead) continue;
            float d = Vector3.Distance(_player.Position, z.Position);
            if (d < minD) { minD = d; target = z; }
        }

        if (target != null)
        {
            bool wasDead = target.IsDead;
            target.TakeDamage(200);
            if (target.IsDead && !wasDead) AwardKill(target);
            _lightningPos = target.Position;
        }
        else
        {
            // Visual-only strike nearby
            float a = (float)(_rng.NextDouble() * Math.PI * 2);
            float d2 = (float)(_rng.NextDouble() * 8f);
            _lightningPos = _player.Position + new Vector3(MathF.Cos(a) * d2, 0, MathF.Sin(a) * d2);
        }
        _lightningFlashTimer = 0.3f;
    }

    void RecordScore()
    {
        if (_dnc == null || _killCount == 0) return;
        _topScores.Add(new RunScore { Nights = _dnc.NightCount, Kills = _killCount, PlayTime = _timePlayed });
        _topScores.Sort((a, b) => (b.Nights * 1000 + b.Kills) - (a.Nights * 1000 + a.Kills));
        if (_topScores.Count > 3) _topScores.RemoveAt(3);
    }

    void Restart()
    {
        RecordScore();
        _craftingOpen     = false;
        _killCount        = 0;
        _deathCount       = 0;
        _nightCleared     = false;
        _clearBannerTimer = 0f;
        _bossWarningTimer = 0f;
        _invincibleTimer  = 0f;
        _spikeTimer       = 0f;
        _mmDirty          = true;
        _mmAge            = 0f;
        _pauseOpen            = false;
        _selectedRecipe       = 0;
        _recipeScrollOffset   = 0;
        _bossKilled           = false;
        _meleeKillMade        = false;
        _itemsCrafted         = 0;
        _achieveBannerTimer   = 0f;
        _gigantKilled         = false;
        _prestigeConfirmTimer = 0f;
        _turretFireInterval   = 2f;
        _rainDay                  = false;
        _rainDaySurvived          = false;
        _berserkNight             = false;
        _blackoutNight            = false;
        _cursedNight              = false;
        _ghostKills               = 0;
        _gorgeTimer               = 0f;
        _eatWindow                = 0f;
        _eatBurst                 = 0;
        _chestOpen                = false;
        _chests.Clear();
        _shakeTimer               = 0f;
        _meleeCombo               = 0;
        _maxComboNight            = 0;
        _meleeComboTimer          = 0f;
        _poisonAccum              = 0f;
        _lightningTimer           = 20f;
        _lightningFlashTimer      = 0f;
        _invincibilityCompleted   = false;
        _timePlayed       = 0f;
        _levelUpTimer     = 0f;
        _waveBannerTimer  = 0f;
        _healAccum        = 0f;
        _explosionTimer   = 0f;
        _fogNight         = false;
        _daySummaryTimer  = 0f;
        _nightKills       = 0;
        _turretTimer      = 0f;
        _turretFlashTimer = 0f;
        Init();
        _gameOver = false;
    }

    public void Draw()
    {
        // Sky color shifts with day phase
        Color sky = _dnc.Phase == DayPhase.Night
            ? (_blackoutNight ? new Color((byte)0,(byte)0,(byte)0,(byte)255)
                              : new Color((byte)10,(byte)10,(byte)30,(byte)255))
            : _dnc.Phase == DayPhase.Warning
                ? new Color((byte)200, (byte)100, (byte)30,  (byte)255)
                : _rainDay
                    ? new Color((byte)50,  (byte)60,  (byte)75,  (byte)255)  // stormy grey
                    : new Color((byte)80,  (byte)160, (byte)240, (byte)255);

        BeginDrawing();
        ClearBackground(sky);

        // Camera with first-person shake
        {
            Vector3 shOff = Vector3.Zero;
            if (_shakeTimer > 0)
            {
                float mag = _shakeTimer * _shakeIntensity * 0.04f;
                float t   = (float)GetTime() * 28f;
                shOff = new Vector3(MathF.Sin(t * 1.7f) * mag, MathF.Sin(t * 2.4f) * mag * 0.4f, 0);
            }
            _camera.Position = _player.EyePos + shOff;
            _camera.Target   = _player.EyePos + _player.Forward + shOff;
        }
        BeginMode3D(_camera);

        float drawDist = _fogNight ? 15f : _blackoutNight ? 12f : 40f;
        _worldRenderer!.Draw(_player.EyePos, drawDist);
        _waves.Draw();

        // Viewmodel
        {
            Vector3 fwd   = _player.Forward;
            Vector3 right = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, fwd));
            Vector3 up    = Vector3.Cross(fwd, right);

            byte selId = _player.HotbarBlocks[_player.SelectedSlot].blockId;

            if (_player.IsGunSelected)
            {
                float   kick    = _gunRecoil * 0.12f;
                Vector3 gunBase = _player.EyePos
                    + right * 0.22f - up * 0.18f
                    + fwd * (0.45f - kick) + up * (kick * 0.5f);

                DrawCube(gunBase, 0.07f, 0.07f, 0.22f, new Color((byte)60,(byte)60,(byte)60,(byte)255));
                DrawCube(gunBase + fwd * 0.18f, 0.04f, 0.04f, 0.14f, new Color((byte)40,(byte)40,(byte)40,(byte)255));
                DrawCube(gunBase - up * 0.07f - fwd * 0.05f, 0.06f, 0.1f, 0.06f, new Color((byte)80,(byte)50,(byte)30,(byte)255));
                if (_gunRecoil > 0.8f)
                    DrawCube(gunBase + fwd * 0.28f, 0.12f, 0.12f, 0.06f, new Color((byte)255,(byte)220,(byte)50,(byte)200));
            }
            else if (selId == 252) // Iron Sword
            {
                float swing = _meleeSwing * 0.45f;
                Vector3 sBase = _player.EyePos
                    + right * 0.20f - up * (0.14f - swing) + fwd * (0.38f + swing * 0.15f);
                DrawCube(sBase, 0.22f, 0.05f, 0.05f,
                    new Color((byte)150,(byte)155,(byte)165,(byte)255));
                DrawCube(sBase - fwd * 0.13f, 0.04f, 0.04f, 0.18f,
                    new Color((byte)80,(byte)50,(byte)20,(byte)255));
                DrawCube(sBase + fwd * 0.16f, 0.048f, 0.058f, 0.36f,
                    new Color((byte)200,(byte)210,(byte)220,(byte)255));
                DrawCube(sBase + fwd * 0.36f + up * 0.01f, 0.025f, 0.03f, 0.08f,
                    new Color((byte)220,(byte)230,(byte)240,(byte)255));
            }
            else if (selId == 253) // Wood Club
            {
                float swing = _meleeSwing * 0.35f;
                Vector3 clubBase = _player.EyePos
                    + right * 0.22f - up * (0.15f - swing) + fwd * (0.4f + swing * 0.2f);
                DrawCube(clubBase, 0.045f, 0.045f, 0.32f,
                    new Color((byte)120,(byte)75,(byte)30,(byte)255));
                DrawCube(clubBase + fwd * 0.18f + up * 0.02f, 0.1f, 0.1f, 0.14f,
                    new Color((byte)139,(byte)90,(byte)40,(byte)255));
            }
            else if (selId == 254) // Stone Sword
            {
                float swing = _meleeSwing * 0.4f;
                Vector3 swordBase = _player.EyePos
                    + right * 0.20f - up * (0.14f - swing) + fwd * (0.38f + swing * 0.15f);
                DrawCube(swordBase, 0.18f, 0.045f, 0.045f,
                    new Color((byte)101,(byte)67,(byte)33,(byte)255));
                DrawCube(swordBase - fwd * 0.12f, 0.04f, 0.04f, 0.16f,
                    new Color((byte)120,(byte)75,(byte)30,(byte)255));
                DrawCube(swordBase + fwd * 0.14f, 0.045f, 0.055f, 0.3f,
                    new Color((byte)160,(byte)160,(byte)165,(byte)255));
                DrawCube(swordBase + fwd * 0.3f + up * 0.01f, 0.025f, 0.03f, 0.1f,
                    new Color((byte)110,(byte)110,(byte)115,(byte)255));
            }
            else if (selId == 247) // Shadow Blade
            {
                float swing = _meleeSwing * 0.5f;
                Vector3 sbBase = _player.EyePos
                    + right * 0.20f - up * (0.14f - swing) + fwd * (0.38f + swing * 0.15f);
                DrawCube(sbBase, 0.28f, 0.055f, 0.055f,
                    new Color((byte)40,(byte)40,(byte)80,(byte)255));
                DrawCube(sbBase - fwd * 0.16f, 0.04f, 0.04f, 0.22f,
                    new Color((byte)30,(byte)20,(byte)20,(byte)255));
                DrawCube(sbBase + fwd * 0.22f, 0.045f, 0.06f, 0.46f,
                    new Color((byte)20,(byte)20,(byte)40,(byte)255));
                DrawCube(sbBase + fwd * 0.47f + up * 0.01f, 0.02f, 0.03f, 0.1f,
                    new Color((byte)100,(byte)120,(byte)200,(byte)255));
            }
            else if (selId == 248) // Steel Sword
            {
                float swing = _meleeSwing * 0.45f;
                Vector3 ssBase = _player.EyePos
                    + right * 0.20f - up * (0.14f - swing) + fwd * (0.38f + swing * 0.15f);
                DrawCube(ssBase, 0.26f, 0.055f, 0.055f,
                    new Color((byte)200,(byte)180,(byte)60,(byte)255));
                DrawCube(ssBase - fwd * 0.14f, 0.04f, 0.04f, 0.2f,
                    new Color((byte)60,(byte)40,(byte)20,(byte)255));
                DrawCube(ssBase + fwd * 0.19f, 0.05f, 0.06f, 0.42f,
                    new Color((byte)220,(byte)235,(byte)245,(byte)255));
                DrawCube(ssBase + fwd * 0.42f + up * 0.01f, 0.02f, 0.03f, 0.1f,
                    new Color((byte)240,(byte)248,(byte)255,(byte)255));
            }
            else if (selId == 249) // Stone Hatchet
            {
                Vector3 hBase = _player.EyePos + right * 0.24f - up * 0.20f + fwd * 0.40f;
                DrawCube(hBase, 0.04f, 0.04f, 0.28f,
                    new Color((byte)101,(byte)67,(byte)33,(byte)255));
                DrawCube(hBase + fwd * 0.14f + up * 0.04f, 0.30f, 0.18f, 0.06f,
                    new Color((byte)110,(byte)110,(byte)115,(byte)255));
                DrawCube(hBase + fwd * 0.20f - up * 0.06f, 0.1f, 0.08f, 0.05f,
                    new Color((byte)90,(byte)90,(byte)95,(byte)255));
            }
            else if (selId == 250) // Iron Pickaxe
            {
                Vector3 pBase = _player.EyePos + right * 0.24f - up * 0.22f + fwd * 0.44f;
                DrawCube(pBase, 0.04f, 0.04f, 0.40f,
                    new Color((byte)101,(byte)67,(byte)33,(byte)255));
                DrawCube(pBase + fwd * 0.22f + up * 0.03f, 0.24f, 0.055f, 0.055f,
                    new Color((byte)190,(byte)195,(byte)205,(byte)255));
                DrawCube(pBase + fwd * 0.29f - up * 0.06f, 0.04f, 0.14f, 0.04f,
                    new Color((byte)170,(byte)175,(byte)185,(byte)255));
            }
            else
            {
                // Default stone pickaxe
                Vector3 pickBase = _player.EyePos
                    + right * 0.24f - up * 0.22f + fwd * 0.42f;
                DrawCube(pickBase, 0.04f, 0.04f, 0.38f,
                    new Color((byte)101,(byte)67,(byte)33,(byte)255));
                DrawCube(pickBase + fwd * 0.2f + up * 0.03f, 0.22f, 0.055f, 0.055f,
                    new Color((byte)128,(byte)128,(byte)128,(byte)255));
                DrawCube(pickBase + fwd * 0.26f - up * 0.05f, 0.04f, 0.12f, 0.04f,
                    new Color((byte)90,(byte)90,(byte)90,(byte)255));
            }
        }

        // Highlight target voxel
        if (_player.TargetVoxel.HasValue)
        {
            var v = _player.TargetVoxel.Value;
            DrawCubeWires(new Vector3(v.X + 0.5f, v.Y + 0.5f, v.Z + 0.5f),
                1.02f, 1.02f, 1.02f, Color.Yellow);
        }
        if (_player.PlaceVoxel.HasValue && IsMouseButtonDown(MouseButton.Right))
        {
            var v = _player.PlaceVoxel.Value;
            var slot = _player.HotbarBlocks[_player.SelectedSlot];
            if (slot.blockId != 0)
            {
                var c = Blocks.Get(slot.blockId).Color;
                DrawCube(new Vector3(v.X + 0.5f, v.Y + 0.5f, v.Z + 0.5f), 1f, 1f, 1f,
                    new Color(c.R, c.G, c.B, (byte)100));
            }
        }

        // Lightning bolt
        if (_lightningFlashTimer > 0)
        {
            float intensity = _lightningFlashTimer / 0.3f;
            byte la = (byte)(int)(intensity * 255);
            DrawLine3D(new Vector3(_lightningPos.X, 28f, _lightningPos.Z),
                       _lightningPos + new Vector3(0, 0.5f, 0),
                       new Color((byte)255,(byte)255,(byte)100,la));
            DrawSphere(_lightningPos + new Vector3(0, 0.5f, 0), 0.6f,
                new Color((byte)255,(byte)240,(byte)50,(byte)(int)(intensity * 200)));
        }

        // Bullets
        foreach (var b in _bullets)
            DrawSphere(b.Pos, 0.07f, new Color((byte)255,(byte)220,(byte)50,(byte)255));

        // Explosion flash
        if (_explosionTimer > 0)
        {
            float t = _explosionTimer / 0.5f; // 1=fresh, 0=gone
            float rad = (1f - t) * 3.8f + 0.2f;
            DrawSphere(_explosionPos, rad,
                new Color((byte)255,(byte)(int)(60+t*100),(byte)10,(byte)(int)(t*170)));
            DrawSphere(_explosionPos, rad * 0.4f,
                new Color((byte)255,(byte)230,(byte)80,(byte)(int)(t*140)));
        }

        // Campfire flames + torch glow (suppressed during blackout)
        if (!_blackoutNight) { DrawCampfireFlames(); DrawTorchGlow(); }
        DrawSpikeDecorations();
        DrawTurretBarrels();

        // Turret muzzle flash
        if (_turretFlashTimer > 0)
            DrawSphere(_turretFlashPos, 0.2f,
                new Color((byte)255,(byte)220,(byte)60,(byte)(int)(_turretFlashTimer/0.15f*200)));

        EndMode3D();

        if (_rainDay && _dnc.Phase != DayPhase.Night) DrawRain();

        // Poison overlay
        if (_player.Poisoned)
        {
            float pulse = (MathF.Sin((float)GetTime() * 4f) + 1f) * 0.5f;
            DrawRectangle(0, 0, GetScreenWidth(), GetScreenHeight(),
                new Color((byte)0,(byte)180,(byte)30,(byte)(int)(pulse * 35 + 8)));
        }

        DrawHUD();

        if (_craftingOpen)            DrawCraftingUI();
        if (_chestOpen)               DrawChestUI();
        if (_pauseOpen)               DrawPauseScreen();
        if (_daySummaryTimer > 0 && !_pauseOpen) DrawDaySummary();
        if (_gameOver)                DrawGameOver();
        if (_helpOpen)                DrawHelpScreen();

        EndDrawing();
    }

}
