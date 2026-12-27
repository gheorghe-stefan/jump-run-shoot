using JumpRunShoot.Engine.Entities;
using JumpRunShoot.Engine.Input;
using JumpRunShoot.Engine.Physics;
using JumpRunShoot.Engine.World;
using Xunit;

namespace JumpRunShoot.Tests;

public class PlayerLocomotionTests
{
    private readonly PlayerEntity _player;
    private readonly InputManager _input;
    private readonly TileGrid _grid;

    public PlayerLocomotionTests()
    {
        _player = new PlayerEntity(new Vector2f(64, 64));
        _input = new InputManager();
        var generator = new WorldGenerator("TEST_LOCOMOTION");
        _grid = new TileGrid(generator);
        _grid.Reset();

        // Create continuous floor at row 10 (Y = 160)
        for (int c = 0; c < 20; c++) _grid.SetTile(c, 10, TileType.Solid);

        // Position player grounded on floor (feet at 160)
        _player.Position = new Vector2f(64, 160 - PlayerEntity.BoxHeight - PlayerEntity.BoxOffset.Y);
        _player.IsGrounded = true;
    }

    [Fact]
    public void Update_WalkingRight_AcceleratesTowardsWalkSpeed()
    {
        _input.HandleKeyDown("ArrowRight");
        _input.AdvanceFrame();
        _player.Update(0.1f, _input, _grid);

        Assert.True(_player.Velocity.X > 0);
        Assert.True(_player.Velocity.X <= PhysicsConstants.WalkSpeed);
        Assert.Equal(Direction.Right, _player.Facing);
    }

    [Fact]
    public void Update_RunningWithShift_ReachesHigherSpeedThanWalk()
    {
        // First test walk max speed
        _input.HandleKeyDown("ArrowRight");
        for (int i = 0; i < 20; i++)
        {
            _input.AdvanceFrame();
            _player.Update(0.05f, _input, _grid);
        }
        float walkMax = _player.Velocity.X;

        // Now activate Run
        _input.HandleKeyDown("ShiftLeft");
        for (int i = 0; i < 20; i++)
        {
            _input.AdvanceFrame();
            _player.Update(0.05f, _input, _grid);
        }
        float runMax = _player.Velocity.X;

        Assert.Equal(PhysicsConstants.WalkSpeed, walkMax, tolerance: 0.1f);
        Assert.Equal(PhysicsConstants.RunSpeed, runMax, tolerance: 0.1f);
        Assert.True(runMax > walkMax);
    }

    [Fact]
    public void Update_ReleasingMovementKeys_DeceleratesWithFriction()
    {
        _player.Velocity.X = PhysicsConstants.WalkSpeed;

        _input.Reset();
        _input.AdvanceFrame();
        _player.Update(0.05f, _input, _grid);

        Assert.True(_player.Velocity.X < PhysicsConstants.WalkSpeed);
        Assert.True(_player.Velocity.X >= 0);
    }

    [Fact]
    public void Update_PressingJump_AppliesJumpImpulse()
    {
        _input.HandleKeyDown("ControlLeft");
        _input.AdvanceFrame();
        float dt = 0.016f;
        _player.Update(dt, _input, _grid);

        // JumpSpeed (-240) plus one frame of gravity (+620 * 0.016)
        float expectedVy = PhysicsConstants.JumpSpeed + PhysicsConstants.Gravity * dt;
        Assert.Equal(expectedVy, _player.Velocity.Y, tolerance: 1.0f);
        Assert.False(_player.IsGrounded);
        Assert.Equal(PlayerState.Jumping, _player.State);
    }

    [Fact]
    public void Update_ReleasingJumpEarly_CutsUpwardAscentVelocity()
    {
        _player.Velocity.Y = -200.0f;
        _player.IsGrounded = false;

        _input.HandleKeyUp("ControlLeft");
        _input.AdvanceFrame();
        float dt = 0.016f;
        _player.Update(dt, _input, _grid);

        // VariableJumpCutSpeed (-70) plus one frame of gravity
        float expectedVy = PhysicsConstants.VariableJumpCutSpeed + PhysicsConstants.Gravity * dt;
        Assert.Equal(expectedVy, _player.Velocity.Y, tolerance: 1.0f);
    }

    [Fact]
    public void Update_DoubleTapRightAndHold_ActivatesSprintUntilReleased()
    {
        // First tap Right (normal walk speed, not sprinting)
        _input.HandleKeyDown("ArrowRight");
        _input.AdvanceFrame();
        _player.Update(0.05f, _input, _grid);
        Assert.False(_player.IsDoubleTapSprinting);

        // Release Right briefly (< 280ms window)
        _input.HandleKeyUp("ArrowRight");
        _input.AdvanceFrame();
        _player.Update(0.05f, _input, _grid);
        Assert.False(_player.IsDoubleTapSprinting);

        // Second tap Right & hold -> activates double-tap Sprint!
        _input.HandleKeyDown("ArrowRight");
        for (int i = 0; i < 10; i++)
        {
            _input.AdvanceFrame();
            _player.Update(0.05f, _input, _grid);
        }
        Assert.True(_player.IsDoubleTapSprinting, "Double-tap Right within window must activate sprint.");
        Assert.Equal(PhysicsConstants.RunSpeed, _player.Velocity.X, tolerance: 0.5f);

        // Releasing Right immediately cancels double-tap Sprint
        _input.HandleKeyUp("ArrowRight");
        _input.AdvanceFrame();
        _player.Update(0.05f, _input, _grid);
        Assert.False(_player.IsDoubleTapSprinting);
    }

    [Fact]
    public void Update_DoubleTapLeft_ActivatesSprint_WhileDirectionReversalOrSlowTapDoesNot()
    {
        // Give ample horizontal runway to the left of starting position
        _player.Position = new Vector2f(220, _player.Position.Y);

        // Quick tap Right then quick tap Left (turning around) must NOT falsely trigger sprint
        _input.HandleKeyDown("ArrowRight");
        _input.AdvanceFrame();
        _player.Update(0.05f, _input, _grid);
        _input.HandleKeyUp("ArrowRight");
        _input.HandleKeyDown("ArrowLeft");
        _input.AdvanceFrame();
        _player.Update(0.05f, _input, _grid);
        Assert.False(_player.IsDoubleTapSprinting, "Switching Right->Left must not trigger double-tap sprint.");

        // Release Left, wait > DoubleTapSprintWindow (0.40s), then press Left again -> still walk speed
        _input.HandleKeyUp("ArrowLeft");
        _input.AdvanceFrame();
        _player.Update(0.40f, _input, _grid);
        _input.HandleKeyDown("ArrowLeft");
        _input.AdvanceFrame();
        _player.Update(0.05f, _input, _grid);
        Assert.False(_player.IsDoubleTapSprinting, "Slow second tap outside 280ms window must not trigger sprint.");

        // Now quick release + second tap Left within window -> triggers Left sprint!
        _input.HandleKeyUp("ArrowLeft");
        _input.AdvanceFrame();
        _player.Update(0.05f, _input, _grid);
        _input.HandleKeyDown("ArrowLeft");
        for (int i = 0; i < 10; i++)
        {
            _input.AdvanceFrame();
            _player.Update(0.05f, _input, _grid);
        }
        Assert.True(_player.IsDoubleTapSprinting);
        Assert.Equal(-PhysicsConstants.RunSpeed, _player.Velocity.X, tolerance: 0.5f);
    }
}
