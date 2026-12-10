using Godot;
using System.Collections.Generic;

public partial class Grass : Node3D
{

	[Export] public Vector2 MapOrigin { get; set; } = new Vector2(-1250f, -1250f);
	[Export] public Vector2 MapSize { get; set; } = new Vector2(2500f, 2500f);
	[Export] public float SlopeStart { get; set; } = 0.35f;
	[Export] public float SlopeEnd { get; set; } = 0.6f;
	[Export] public float GrassThreshold { get; set; } = 0.5f;

	[Export] public MeshInstance3D Terrain { get; set; }
	[Export] public Texture2D Mask { get; set; }
	[Export] public Material GrassMaterial { get; set; }
	[Export] public Mesh GrassMesh { get; set; }

	[Export] public Node3D RoadsRoot { get; set; }
	[Export] public float RoadClearance { get; set; } = 4.0f;
	[Export] public float RoadFade { get; set; } = 2.0f;

	private readonly List<(Vector2 a, Vector2 b)> _roadSegs = new();

	[Export] public float ChunkSize { get; set; } = 50f;
	[Export] public float ViewDistance { get; set; } = 100f;
	[Export] public float Density { get; set; } = 1.5f;
	[Export] public float MinUp { get; set; } = 0.85f;
	[Export] public float MinMask { get; set; } = 0.5f;
	[Export] public float MinHeight { get; set; } = 0.0f;
	[Export] public Vector2 ScaleRange { get; set; } = new Vector2(0.7f, 1.4f);
	[Export] public int ChunksPerFrame { get; set; } = 2;

	[Export] public float FadeStart { get; set; } = 0.5f;
	[Export] public float FadeEnd { get; set; } = 0.8f;

	private struct Tri
	{
		public Vector3 A, B, C;
		public Vector2 UA, UB, UC;
		public Vector3 N;
		public float Area;
	}

	private readonly Dictionary<Vector2I, List<Tri>> _bins = new();
	private readonly Dictionary<Vector2I, MultiMeshInstance3D> _chunks = new();
	private Mesh _mesh;
	private Image _img;

	public override void _Ready()
	{
		_mesh = GrassMesh;
		if (_mesh == null || Terrain == null || Mask == null)
		{
			GD.PushError("Grass: assign Terrain and Mask, and check MeshPath.");
			SetProcess(false);
			return;
		}

		_img = Mask.GetImage();
		if (_img.IsCompressed()) _img.Decompress();

		BuildBins();
		CollectRoads();
	}

	private void BuildBins()
	{
		var xf = Terrain.GlobalTransform;
		var mesh = Terrain.Mesh;

		for (int s = 0; s < mesh.GetSurfaceCount(); s++)
		{
			var arrays = mesh.SurfaceGetArrays(s);
			var verts = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
			var uvs = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
			var idxVar = arrays[(int)Mesh.ArrayType.Index];
			int[] idx;
			if (idxVar.VariantType == Variant.Type.Nil)
			{
				idx = new int[verts.Length];
				for (int k = 0; k < idx.Length; k++) idx[k] = k;
			}
			else idx = idxVar.AsInt32Array();

			for (int i = 0; i + 2 < idx.Length; i += 3)
			{
				var a = xf * verts[idx[i]];
				var b = xf * verts[idx[i + 1]];
				var c = xf * verts[idx[i + 2]];
				var cross = (b - a).Cross(c - a);
				float area = cross.Length() * 0.5f;
				if (area < 0.0001f) continue;

				var n = cross.Normalized();
				if (n.Y < 0f) n = -n;
				if (n.Y < MinUp) continue;

				var tri = new Tri
				{
					A = a,
					B = b,
					C = c,
					N = n,
					Area = area,
					UA = uvs[idx[i]],
					UB = uvs[idx[i + 1]],
					UC = uvs[idx[i + 2]]
				};

				float minX = Mathf.Min(a.X, Mathf.Min(b.X, c.X));
				float maxX = Mathf.Max(a.X, Mathf.Max(b.X, c.X));
				float minZ = Mathf.Min(a.Z, Mathf.Min(b.Z, c.Z));
				float maxZ = Mathf.Max(a.Z, Mathf.Max(b.Z, c.Z));

				int x0 = Mathf.FloorToInt(minX / ChunkSize), x1 = Mathf.FloorToInt(maxX / ChunkSize);
				int z0 = Mathf.FloorToInt(minZ / ChunkSize), z1 = Mathf.FloorToInt(maxZ / ChunkSize);

				for (int cx = x0; cx <= x1; cx++)
					for (int cz = z0; cz <= z1; cz++)
					{
						var cell = new Vector2I(cx, cz);
						if (!_bins.TryGetValue(cell, out var list))
							_bins[cell] = list = new List<Tri>();
						list.Add(tri);
					}
			}
		}
	}

	public override void _Process(double delta)
	{
		var cam = GetViewport().GetCamera3D();
		if (cam == null) return;

		Vector3 p = cam.GlobalPosition;
		var center = new Vector2I(Mathf.FloorToInt(p.X / ChunkSize), Mathf.FloorToInt(p.Z / ChunkSize));
		int r = Mathf.CeilToInt(ViewDistance / ChunkSize) + 1;

		var remove = new List<Vector2I>();
		foreach (var kv in _chunks)
		{
			var cc = ChunkCenter(kv.Key);
			if (new Vector2(cc.X - p.X, cc.Y - p.Z).Length() > ViewDistance + ChunkSize)
				remove.Add(kv.Key);
		}
		foreach (var cell in remove)
		{
			_chunks[cell]?.QueueFree();
			_chunks.Remove(cell);
		}

		var wanted = new List<Vector2I>();
		for (int x = -r; x <= r; x++)
			for (int z = -r; z <= r; z++)
			{
				var cell = center + new Vector2I(x, z);
				if (_chunks.ContainsKey(cell)) continue;
				var cc = ChunkCenter(cell);
				if (new Vector2(cc.X - p.X, cc.Y - p.Z).Length() > ViewDistance + ChunkSize * 0.5f) continue;
				wanted.Add(cell);
			}

		wanted.Sort((a, b) =>
		{
			var ca = ChunkCenter(a); var cb = ChunkCenter(b);
			float da = new Vector2(ca.X - p.X, ca.Y - p.Z).LengthSquared();
			float db = new Vector2(cb.X - p.X, cb.Y - p.Z).LengthSquared();
			return da.CompareTo(db);
		});

		for (int i = 0; i < wanted.Count && i < ChunksPerFrame; i++)
			_chunks[wanted[i]] = BuildChunk(wanted[i]);
	}

	private Vector2 ChunkCenter(Vector2I cell) =>
		new Vector2((cell.X + 0.5f) * ChunkSize, (cell.Y + 0.5f) * ChunkSize);

	private MultiMeshInstance3D BuildChunk(Vector2I cell)
	{
		if (!_bins.TryGetValue(cell, out var tris)) return null;

		var rng = new RandomNumberGenerator();
		rng.Seed = (ulong)((long)cell.X * 73856093L ^ (long)cell.Y * 19349663L);

		float minX = cell.X * ChunkSize, maxX = minX + ChunkSize;
		float minZ = cell.Y * ChunkSize, maxZ = minZ + ChunkSize;
		var xforms = new List<Transform3D>();

		float reach = RoadClearance + RoadFade;
		var nearSegs = new List<(Vector2 a, Vector2 b)>();
		foreach (var sg in _roadSegs)
		{
			float sMinX = Mathf.Min(sg.a.X, sg.b.X) - reach, sMaxX = Mathf.Max(sg.a.X, sg.b.X) + reach;
			float sMinZ = Mathf.Min(sg.a.Y, sg.b.Y) - reach, sMaxZ = Mathf.Max(sg.a.Y, sg.b.Y) + reach;
			if (sMaxX < minX || sMinX > maxX || sMaxZ < minZ || sMinZ > maxZ) continue;
			nearSegs.Add(sg);
		}

		foreach (var t in tris)
		{
			float expected = t.Area * Density;
			int count = Mathf.FloorToInt(expected);
			if (rng.Randf() < expected - count) count++;

			for (int k = 0; k < count; k++)
			{
				float r1 = Mathf.Sqrt(rng.Randf());
				float r2 = rng.Randf();
				float wa = 1f - r1, wb = r1 * (1f - r2), wc = r1 * r2;
				Vector3 pos = t.A * wa + t.B * wb + t.C * wc;

				if (pos.X < minX || pos.X >= maxX || pos.Z < minZ || pos.Z >= maxZ) continue;
				if (pos.Y < MinHeight) continue;

				if (nearSegs.Count > 0)
				{
					var pt = new Vector2(pos.X, pos.Z);
					float best = float.MaxValue;
					foreach (var sg in nearSegs)
					{
						float d = pt.DistanceTo(Geometry2D.GetClosestPointToSegment(pt, sg.a, sg.b));
						if (d < best) best = d;
					}
					if (best < RoadClearance) continue;
					if (best < reach)
					{
						float roadChance = (best - RoadClearance) / RoadFade;
						if (rng.Randf() > roadChance) continue;
					}
				}

				Vector2 uv = new Vector2((pos.X - MapOrigin.X) / MapSize.X, (pos.Z - MapOrigin.Y) / MapSize.Y);
				if (uv.X < 0f || uv.X > 1f || uv.Y < 0f || uv.Y > 1f) continue;

				int px = Mathf.Clamp((int)(uv.X * _img.GetWidth()), 0, _img.GetWidth() - 1);
				int py = Mathf.Clamp((int)(uv.Y * _img.GetHeight()), 0, _img.GetHeight() - 1);
				Color m = _img.GetPixel(px, py);

				float slope = 1f - Mathf.Clamp(t.N.Y, 0f, 1f);
				float rockMix = Mathf.SmoothStep(SlopeStart, SlopeEnd, slope);

				float r = m.R * (1f - rockMix);
				float g = m.G * (1f - rockMix);
				float b = m.B * (1f - rockMix) + rockMix;
				float grassWeight = r / Mathf.Max(r + g + b, 0.0001f);

				float tt = Mathf.Clamp((grassWeight - FadeStart) / (FadeEnd - FadeStart), 0f, 1f);
				float chance = tt * tt * (3f - 2f * tt);
				if (chance <= 0f) continue;
				if (rng.Randf() > chance) continue;

				float scale = rng.RandfRange(ScaleRange.X, ScaleRange.Y);
				var basis = new Basis(Vector3.Up, rng.Randf() * Mathf.Tau).Scaled(Vector3.One * scale);
				xforms.Add(new Transform3D(basis, pos));
			}
		}

		if (xforms.Count == 0) return null;

		var mm = new MultiMesh
		{
			TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
			Mesh = _mesh,
			InstanceCount = xforms.Count
		};
		for (int i = 0; i < xforms.Count; i++) mm.SetInstanceTransform(i, xforms[i]);

		var mmi = new MultiMeshInstance3D
		{
			Multimesh = mm,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			VisibilityRangeEnd = ViewDistance,
			VisibilityRangeEndMargin = 10f
		};
		if (GrassMaterial != null) mmi.MaterialOverride = GrassMaterial;

		AddChild(mmi);
		return mmi;
	}

	private void CollectRoads()
	{
		_roadSegs.Clear();
		if (RoadsRoot == null) return;

		var paths = RoadsRoot.FindChildren("*", "Path3D", true, false);
		if (RoadsRoot is Path3D self) paths.Add(self);

		foreach (var node in paths)
		{
			var path = (Path3D)node;
			if (path.Curve == null) continue;

			var pts = path.Curve.GetBakedPoints();
			int step = Mathf.Max(1, Mathf.RoundToInt(1.0f / Mathf.Max(path.Curve.BakeInterval, 0.01f)));

			Vector2 prev = default;
			bool has = false;
			for (int i = 0; i < pts.Length; i += step)
			{
				var w = path.GlobalTransform * pts[i];
				var p = new Vector2(w.X, w.Z);
				if (has) _roadSegs.Add((prev, p));
				prev = p;
				has = true;
			}
			var last = path.GlobalTransform * pts[pts.Length - 1];
			_roadSegs.Add((prev, new Vector2(last.X, last.Z)));
		}
	}
}