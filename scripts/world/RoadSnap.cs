using Godot;

[Tool]
public partial class RoadSnap : Path3D
{
	[Export] public float Lift { get; set; } = 0.2f;

	private bool _snapNow = false;

	[Export]
	public bool SnapNow
	{
		get => _snapNow;
		set
		{
			_snapNow = false;
			if (value && IsInsideTree())
			{
				Snap();
			}
		}
	}
	[Export] public float Smoothness { get; set; } = 0.33f;

	private bool _smoothNow = false;

	[Export]
	public bool SmoothNow
	{
		get => _smoothNow;
		set
		{
			_smoothNow = false;
			if (value && IsInsideTree())
				SmoothCorners();
		}
	}

	private void SmoothCorners()
	{
		if (Curve == null || Curve.PointCount < 3) return;

		int n = Curve.PointCount;
		for (int i = 0; i < n; i++)
		{
			Vector3 p = Curve.GetPointPosition(i);
			Vector3 prev = i > 0 ? Curve.GetPointPosition(i - 1) : p;
			Vector3 next = i < n - 1 ? Curve.GetPointPosition(i + 1) : p;

			Vector3 dir = (next - prev);
			if (dir.LengthSquared() < 0.0001f) continue;
			dir = dir.Normalized();

			float lenOut = p.DistanceTo(next) * Smoothness;
			float lenIn = p.DistanceTo(prev) * Smoothness;

			Curve.SetPointOut(i, i < n - 1 ? dir * lenOut : Vector3.Zero);
			Curve.SetPointIn(i, i > 0 ? -dir * lenIn : Vector3.Zero);
		}
	}

	private void Snap()
	{
		if (Curve == null) return;
		for (int i = Curve.PointCount - 1; i > 0; i--)
		{
			if (Curve.GetPointPosition(i).DistanceTo(Curve.GetPointPosition(i - 1)) < 0.5f)
				Curve.RemovePoint(i);
		}

		var space = GetWorld3D().DirectSpaceState;

		for (int i = 0; i < Curve.PointCount; i++)
		{
			Vector3 p = GlobalTransform * Curve.GetPointPosition(i);

			var query = PhysicsRayQueryParameters3D.Create(
				p + Vector3.Up * 2000f,
				p + Vector3.Down * 2000f);

			var hit = space.IntersectRay(query);

			if (hit.Count > 0)
			{
				Vector3 hitPos = (Vector3)hit["position"];
				Curve.SetPointPosition(i, ToLocal(hitPos + Vector3.Up * Lift));
			}
		}
	}
}