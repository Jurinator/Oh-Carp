using Godot;
using System;

public partial class movement : CharacterBody3D
{
	public float Speed = 5.0f;
	public const float JumpVelocity = 4.5f;

	public float BobStepDistance = 6.0f; // bob na tok metra
	public float BobAmplitude = 0.2f;   // kok visok boba
	public float BobSmoothness = 12.0f;

	float mouse_sens = .1f;
	float r_x = 0f;
	float r_y = 0f;

	float _distanceTraveled = 0f;
	float _baseCamY = 0f;

	[Export] Camera3D cam;

	public override void _Ready()
	{
		Input.MouseMode = Input.MouseModeEnum.Captured;
		if (cam != null)
		{
			_baseCamY = cam.Position.Y;
		}
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is InputEventMouseMotion e)
		{
			r_y -= e.Relative.X * mouse_sens;
			r_x -= e.Relative.Y * mouse_sens;

			r_x = Mathf.Clamp(r_x, -90f, 90f);

			Vector3 rot = RotationDegrees;
			rot.Y = r_y;
			RotationDegrees = rot;

			if (cam != null)
			{
				rot = cam.RotationDegrees;
				rot.X = r_x;
				cam.RotationDegrees = rot;
			}
		}
	}

	public override void _PhysicsProcess(double delta)
	{
		float dt = (float)delta;
		Vector3 velocity = Velocity;

		// Add the gravity.
		if (!IsOnFloor())
		{
			velocity += GetGravity() * dt;
		}

		// Handle Jump.
		if (Input.IsActionJustPressed("ui_accept") && IsOnFloor())
		{
			velocity.Y = JumpVelocity;
		}

		if (Input.IsActionPressed("Sprint"))
		{
			Speed = 10f;
		}
		else
		{
			Speed = 5f;
		}

		// Get the input direction and handle the movement/deceleration.
		// As good practice, you should replace UI actions with custom gameplay actions.
		Vector2 inputDir = Input.GetVector("ui_left", "ui_right", "ui_up", "ui_down");
		Vector3 direction = (Transform.Basis * new Vector3(inputDir.X, 0, inputDir.Y)).Normalized();
		if (direction != Vector3.Zero)
		{
			velocity.X = direction.X * Speed;
			velocity.Z = direction.Z * Speed;
		}
		else
		{
			velocity.X = Mathf.MoveToward(Velocity.X, 0, Speed);
			velocity.Z = Mathf.MoveToward(Velocity.Z, 0, Speed);
		}

		Vector3 prevPos = GlobalPosition;
		Velocity = velocity;
		MoveAndSlide();

		UpdateCameraBob(prevPos, dt);
	}

	private void UpdateCameraBob(Vector3 prevPos, float dt)
	{
		if (cam == null) return;

		if (IsOnFloor())
		{
			Vector2 deltaXZ = new Vector2(GlobalPosition.X - prevPos.X, GlobalPosition.Z - prevPos.Z);
			_distanceTraveled += deltaXZ.Length();
		}

		float phase = (_distanceTraveled / BobStepDistance) * Mathf.Tau;
		float targetBobOffset = IsOnFloor() ? -Mathf.Abs(Mathf.Sin(phase)) * BobAmplitude : 0f;

		Vector3 camPos = cam.Position;
		float targetY = _baseCamY + targetBobOffset;
		camPos.Y = Mathf.Lerp(camPos.Y, targetY, 1.0f - Mathf.Exp(-BobSmoothness * dt));
		cam.Position = camPos;
	}
}