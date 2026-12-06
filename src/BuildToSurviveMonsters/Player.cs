using System;
using System.Collections.Generic;
using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

// First-person player: movement, voxel collision, mining, building.
public class Player
{
    public Vector3 Position;
    public float   Yaw;      // degrees, horizontal look
    public float   Pitch;    // degrees, vertical look
    public int     HP    = 100;
    public int     MaxHP = 100;

    // Simple hotbar: slot → (blockId, count). 0 = empty. 255 = gun.
    public (byte blockId, int count)[] HotbarBlocks = new (byte, int)[9];
    public int SelectedSlot = 0;

    public bool IsGunSelected => HotbarBlocks[SelectedSlot].blockId == 255;

    // Resources collected: blockId → count
    public Inventory Inventory = new();

    // Mining progress: voxel → remaining HP
    readonly Dictionary<Vector3Int, int> _mineHP = new();

    const float MoveSpeed    = 5f;
    const float Gravity      = -20f;
    const float JumpSpeed    = 7f;
    const float Sensitivity  = 0.12f;
    const float MineRange    = 5f;
    const float PlaceRange   = 5f;
    const float Width        = 0.6f;
    const float Height       = 1.8f;
    const float EyeHeight    = 1.6f;

    const float StepHeight   = 1f;     // auto-climb ledges up to one block
    const float CoyoteTime   = 0.1f;   // can still jump this long after walking off an edge
    const float JumpBuffer   = 0.1f;   // a jump pressed this long before landing still counts
    const float MaxFallSpeed = 40f;
    const float MaxSubstep   = 0.4f;   // longest move between two collision checks
    const float Skin         = 0.001f; // gap kept between the player and a block face

    float _velY;
    bool  _grounded;
    float _coyoteTimer;
    float _jumpBufferTimer;
    float _eyeOffset;                  // < 0 right after a step-up, eases back to 0

    public bool  Grounded  => _grounded;
    public float VelocityY => _velY;

    readonly VoxelWorld _world;

    public Player(VoxelWorld world, Vector3 startPos)
    {
        _world   = world;
        Position = startPos;

        Inventory.Add(2, 10); // stone
        Inventory.Add(3, 10); // wood
        Ammo = 30;
        HotbarBlocks[0] = (255, 0); // slot 0 = gun
        HotbarBlocks[1] = (5,   0); // slot 1 = stone wall
        HotbarBlocks[2] = (4,   0); // slot 2 = plank wall
        HotbarBlocks[3] = (12,  0); // slot 3 = iron wall
        HotbarBlocks[4] = (13,  0); // slot 4 = campfire
        HotbarBlocks[5] = (16,  0); // slot 5 = torch
        HotbarBlocks[6] = (17,  0); // slot 6 = spike trap
        HotbarBlocks[7] = (20,  0); // slot 7 = turret
        HotbarBlocks[8] = (21,  0); // slot 8 = chest
    }

    public Vector3 EyePos => Position + new Vector3(0, EyeHeight + _eyeOffset, 0);

    // Camera direction from yaw/pitch
    public Vector3 Forward
    {
        get
        {
            float yR = Yaw * MathF.PI / 180f;
            float pR = Pitch * MathF.PI / 180f;
            return new Vector3(
                MathF.Cos(pR) * MathF.Sin(yR),
                MathF.Sin(pR),
                MathF.Cos(pR) * MathF.Cos(yR));
        }
    }

    public void Update(float dt)
    {
        HandleLook();
        HandleMovement(dt);
        HandleMining(dt);
        HandleHotbar();
    }

    void HandleLook()
    {
        Vector2 md = GetMouseDelta();
        Yaw   -= md.X * Sensitivity;
        Pitch += md.Y * Sensitivity;
        Pitch  = Math.Clamp(Pitch, -89f, 89f);
    }

    // ── Movement + voxel AABB collision ──────────────────────────────────────

    void HandleMovement(float dt)
    {
        float yR = Yaw * MathF.PI / 180f;
        Vector3 forward = new(MathF.Sin(yR), 0, MathF.Cos(yR));
        Vector3 right   = new(MathF.Cos(yR), 0, -MathF.Sin(yR));

        Vector3 move = Vector3.Zero;
        if (IsKeyDown(KeyboardKey.W) || IsKeyDown(KeyboardKey.Up))    move += forward;
        if (IsKeyDown(KeyboardKey.S) || IsKeyDown(KeyboardKey.Down))  move -= forward;
        if (IsKeyDown(KeyboardKey.A) || IsKeyDown(KeyboardKey.Left))  move += right;
        if (IsKeyDown(KeyboardKey.D) || IsKeyDown(KeyboardKey.Right)) move -= right;
        if (move.LengthSquared() > 0) move = Vector3.Normalize(move);

        // Sprint
        bool wantSprint = IsKeyDown(KeyboardKey.LeftShift) && move.LengthSquared() > 0;
        if (_staminaEmpty && Stamina >= 30f) _staminaEmpty = false;
        if (_staminaEmpty) wantSprint = false;
        if (wantSprint && Stamina > 0)
        {
            _sprinting = true;
            Stamina = Math.Max(0f, Stamina - StaminaDrain * dt);
            if (Stamina <= 0f) _staminaEmpty = true;
        }
        else
        {
            _sprinting = false;
            Stamina = Math.Min(StaminaMax, Stamina + StaminaRegen * dt);
        }

        float effectiveSpeed = (MoveSpeed + SpeedBonus) * (_sprinting ? 1.8f : 1f) * SlowFactor;
        Move(move, effectiveSpeed, IsKeyPressed(KeyboardKey.Space), dt);
    }

    // Movement maths with no input reading, so tests can drive it.
    // wishDir is a horizontal unit vector (or zero); speed is in blocks per second.
    public void Move(Vector3 wishDir, float speed, bool jumpPressed, float dt)
    {
        // Jump forgiveness: remember a recent press and a recent time on the ground.
        _coyoteTimer     = _grounded   ? CoyoteTime : _coyoteTimer - dt;
        _jumpBufferTimer = jumpPressed ? JumpBuffer : _jumpBufferTimer - dt;
        if (_jumpBufferTimer > 0 && _coyoteTimer > 0)
        {
            _velY = JumpSpeed;
            _jumpBufferTimer = _coyoteTimer = 0;
            _grounded = false;
        }

        // Horizontal: X then Z, so pushing diagonally into a wall slides along it.
        MoveAxis(0, wishDir.X * speed * dt);
        MoveAxis(2, wishDir.Z * speed * dt);

        // Vertical
        _velY = Math.Max(_velY + Gravity * dt, -MaxFallSpeed);
        bool wasFalling = _velY < 0;
        _grounded = false;
        if (!MoveAxis(1, _velY * dt))
        {
            _grounded = wasFalling;   // landed (or standing); otherwise hit a ceiling
            _velY = 0;
        }

        // After a step-up the body is a block higher at once; let the camera follow smoothly.
        _eyeOffset *= MathF.Exp(-15f * dt);
        if (MathF.Abs(_eyeOffset) < 0.001f) _eyeOffset = 0;
    }

    // Moves along one axis (0 = X, 1 = Y, 2 = Z) in short steps.
    // Returns false if a block stopped the move; the player is then flush against it.
    bool MoveAxis(int axis, float d)
    {
        while (d != 0)
        {
            float step = Math.Clamp(d, -MaxSubstep, MaxSubstep);
            d -= step;
            if (!MoveAxisOnce(axis, step)) return false;
        }
        return true;
    }

    bool MoveAxisOnce(int axis, float d)
    {
        Vector3 target = Position + Axis(axis) * d;
        if (!OverlapsVoxels(target)) { Position = target; return true; }

        // Walking into a low ledge: climb it if there is head room above both spots.
        if (axis != 1 && _grounded)
        {
            Vector3 lift = new(0, StepHeight, 0);
            if (!OverlapsVoxels(Position + lift) && !OverlapsVoxels(target + lift))
            {
                Position   = target + lift;
                _eyeOffset -= StepHeight;
                return true;
            }
        }

        // Blocked: move right up to the block face instead of stopping short.
        float p = Component(Position, axis);
        float lo = axis == 1 ? 0f : Width / 2f;            // body extent below / behind the position
        float hi = axis == 1 ? Height : Width / 2f;        // and above / in front of it
        float flush = d > 0
            ? MathF.Floor(p + d + hi) - hi - Skin
            : MathF.Floor(p + d - lo) + 1f + lo + Skin;
        flush = d > 0 ? Math.Clamp(flush, p, p + d) : Math.Clamp(flush, p + d, p);   // never backwards
        Vector3 snapped = Position + Axis(axis) * (flush - p);
        if (!OverlapsVoxels(snapped)) Position = snapped;
        return false;
    }

    static Vector3 Axis(int axis) => axis == 0 ? Vector3.UnitX : axis == 1 ? Vector3.UnitY : Vector3.UnitZ;
    static float Component(Vector3 v, int axis) => axis == 0 ? v.X : axis == 1 ? v.Y : v.Z;

    bool OverlapsVoxels(Vector3 p) => OverlapsVoxels(p.X, p.Y, p.Z);

    // Returns true if the player AABB at (x,y,z) overlaps any solid voxel
    bool OverlapsVoxels(float px, float py, float pz)
    {
        const float hw = Width / 2f;
        int x0 = (int)MathF.Floor(px - hw),     x1 = (int)MathF.Floor(px + hw);
        int y0 = (int)MathF.Floor(py),           y1 = (int)MathF.Floor(py + Height - Skin / 2f);
        int z0 = (int)MathF.Floor(pz - hw),     z1 = (int)MathF.Floor(pz + hw);

        for (int x = x0; x <= x1; x++)
        for (int y = y0; y <= y1; y++)
        for (int z = z0; z <= z1; z++)
            if (_world.IsSolid(x, y, z)) return true;

        return false;
    }

    // ── Mining & Building ─────────────────────────────────────────────────────

    public Vector3Int? TargetVoxel;    // voxel under crosshair
    public Vector3Int? PlaceVoxel;     // adjacent voxel for building

    void HandleMining(float dt)
    {
        // Raycast every frame to find target voxel
        TargetVoxel = null;
        PlaceVoxel  = null;

        if (_world.Raycast(EyePos, Forward, MineRange, out var hit, out var face))
        {
            TargetVoxel = hit;
            PlaceVoxel  = hit + face;

            // Left-hold = mine (only when not holding a weapon)
            if (!IsWeaponSelected && IsMouseButtonDown(MouseButton.Left))
            {
                if (!_mineHP.TryGetValue(hit, out int hp))
                {
                    var def = Blocks.Get(_world.GetVoxel(hit.X, hit.Y, hit.Z));
                    hp = def.MaxHP + _world.GlobalBlockHPBonus;
                }
                // Each frame held = 1 "tick" (simple: 1 tick per frame, MaxHP ticks to break)
                hp -= MineTickDamage;
                if (hp <= 0)
                {
                    _mineHP.Remove(hit);
                    var def = Blocks.Get(_world.GetVoxel(hit.X, hit.Y, hit.Z));
                    _world.SetVoxel(hit.X, hit.Y, hit.Z, 0);
                    // Add drops to inventory
                    if (def.DropId != 0)
                    {
                        int amount = Random.Shared.Next(def.DropMin, def.DropMax + 1);
                        Inventory.Add((byte)def.DropId, amount);
                    }
                }
                else
                {
                    _mineHP[hit] = hp;
                }
            }
            else
            {
                _mineHP.Remove(hit); // released before breaking
            }

            // Right-click = place block
            if (IsMouseButtonPressed(MouseButton.Right) && PlaceVoxel.HasValue)
            {
                var pv = PlaceVoxel.Value;
                const float hw = Width / 2f;
                bool wouldTrap =
                    pv.X < Position.X + hw  && pv.X + 1 > Position.X - hw &&
                    pv.Y < Position.Y + Height && pv.Y + 1 > Position.Y &&
                    pv.Z < Position.Z + hw  && pv.Z + 1 > Position.Z - hw;
                if (!wouldTrap)
                {
                    var slot = HotbarBlocks[SelectedSlot];
                    if (slot.blockId != 0 && slot.blockId != 255)
                    {
                        var def = Blocks.Get(slot.blockId);
                        if (def.IsBuildable)
                        {
                            byte costId = slot.blockId == 4  ? (byte)3   // plank wall = wood
                                        : slot.blockId == 12 ? (byte)8   // iron wall  = iron
                                        : slot.blockId == 13 ? (byte)3   // campfire   = wood
                                        : slot.blockId == 16 ? (byte)3   // torch      = wood
                                        : slot.blockId == 20 ? (byte)8   // turret     = iron
                                        : slot.blockId == 21 ? (byte)3   // chest      = wood
                                        : (byte)2;                        // stone wall = stone
                            int  cost   = slot.blockId == 12 ? 3
                                        : slot.blockId == 13 ? 3
                                        : slot.blockId == 16 ? 1
                                        : slot.blockId == 20 ? 3
                                        : slot.blockId == 21 ? 4         // chest costs 4 wood
                                        : 2;
                            if (Inventory.TryTake(costId, cost))
                            {
                                _world.SetVoxel(pv.X, pv.Y, pv.Z, slot.blockId);
                                BlocksPlaced++;
                            }
                        }
                    }
                }
            }
        }
        else
        {
            _mineHP.Clear(); // not looking at anything
        }
    }

    // ── Hotbar ────────────────────────────────────────────────────────────────

    void HandleHotbar()
    {
        float scroll = GetMouseWheelMove();
        if (scroll > 0) SelectedSlot = (SelectedSlot - 1 + 9) % 9;
        if (scroll < 0) SelectedSlot = (SelectedSlot + 1) % 9;

        for (int i = 0; i < 9; i++)
            if (IsKeyPressed(KeyboardKey.One + i))
                SelectedSlot = i;
    }

    public int   Ammo;
    public int   ArmorTier  = 0; // 0=none  1=wood(-15%)  2=stone(-35%)  3=iron(-55%)
    public float Hunger     = 100f;
    public float Thirst     = 100f;
    public bool  Invincible  = false;
    public int   XP          = 0;
    public int   Level       = 0;
    public float SpeedBonus  = 0f;
    public float HealRate    = 0f;
    public float SlowFactor              = 1f;
    public float PoisonTimer            = 0f;
    public bool  Poisoned               => PoisonTimer > 0;
    public int   BlocksPlaced           = 0;
    public float MeleeDamageMultiplier  = 1f;
    public int   Explosives  = 0;
    public float Stamina     = 100f;
    public bool  Sprinting   => _sprinting;

    bool _sprinting     = false;
    bool _staminaEmpty  = false;

    const float StaminaMax   = 100f;
    const float StaminaDrain = 30f;
    const float StaminaRegen = 15f;

    public bool IsMeleeSelected  => HotbarBlocks[SelectedSlot].blockId is 247 or 248 or 252 or 253 or 254;
    public bool IsWeaponSelected => IsGunSelected || IsMeleeSelected;

    // Mining speed: pickaxes deal more hp damage per tick
    public int MineTickDamage
    {
        get
        {
            byte id = HotbarBlocks[SelectedSlot].blockId;
            return id == 250 ? 3 : id == 249 ? 2 : 1;
        }
    }

    public void TakeDamage(int amount)
    {
        float reduction = ArmorTier == 3 ? 0.55f
                        : ArmorTier == 2 ? 0.35f
                        : ArmorTier == 1 ? 0.15f : 0f;
        amount = Math.Max(1, (int)(amount * (1f - reduction)));
        HP = Math.Max(0, HP - amount);
    }

    public bool IsDead => HP <= 0;

    public void Respawn(Vector3 spawnPos)
    {
        Position   = spawnPos;
        HP         = 50;
        Invincible = true;
        _velY      = 0;
        _grounded  = false;
        _eyeOffset = _coyoteTimer = _jumpBufferTimer = 0;
    }
}
