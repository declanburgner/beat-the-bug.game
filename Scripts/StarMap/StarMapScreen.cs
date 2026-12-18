using System.Collections.Generic;
using BeatTheBug.Core;
using BeatTheBug.UI;
using BeatTheBug.World;
using Godot;

namespace BeatTheBug.StarMap;

/// <summary>
/// 3D seeded star map: 25 worlds spread through a galactic disc, 12 occupied by bugs.
/// Orbit with right-drag, pan with WASD (Space/Ctrl for up/down), zoom with the wheel, click to select.
/// Unexplored worlds are unlabeled.
/// </summary>
public partial class StarMapScreen : Control
{
    Galaxy G => Main.I.Galaxy;
    GameState S => Main.State;

    Camera3D _cam;
    Node3D _world, _selRing, _curRing, _fleet;
    Ship.EscortWing _wing;
    MeshInstance3D _route;
    ColorRect _flash;
    readonly List<Node3D> _planets = new();
    readonly List<Label3D> _labels = new();
    readonly Dictionary<int, Node3D> _enemyMarkers = new();

    Vector3 _focus, _focusTarget;
    float _yaw = 0.6f, _pitch = -0.55f, _dist = 260f, _distTarget = 260f;
    int _selected = -1;
    int _selectedShip = -1;
    bool _homeSelected;
    bool _dragging;
    float _warpT = -1f;
    int _warpTarget = -1;
    VBoxContainer _info;
    Label _footer;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        // Size explicitly from the viewport: the parent is a plain Node, so anchors alone are not reliable.
        FitToViewport();
        GetViewport().SizeChanged += FitToViewport;
        try
        {
            Build();
        }
        catch (System.Exception ex)
        {
            GD.PushError($"Star map failed to build: {ex}");
            var err = Ui.Label($"Star map error:\n{ex.Message}", 20, new Color(1f, 0.4f, 0.3f));
            err.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            Ui.Place(err, this, 0f, 0f, new Vector2(30, 90), new Vector2(900, 400));
        }
    }

    void FitToViewport()
    {
        Position = Vector2.Zero;
        Size = GetViewportRect().Size;
    }

    void Build()
    {
        if (S.CurrentStar < 0 || S.CurrentStar >= G.Stars.Count) S.CurrentStar = G.HomeStar;
        S.MarkExplored(S.CurrentStar);
        _selected = S.CurrentStar;
        _focus = _focusTarget = G.Stars[S.CurrentStar].Position;

        // 3D nodes render straight into the main viewport (no SubViewport), behind this Control's UI.
        _world = new Node3D();
        AddChild(_world);
        BuildScene();
        _cam.MakeCurrent();
        UpdateCamera();
        UpdateFleet(G.Stars[S.CurrentStar].Position, _selected, 1f);
        _wing.SetShips(Ship.EscortWing.SquadColors(S));

        _flash = new ColorRect { Color = new Color(0.8f, 0.9f, 1f, 0f), MouseFilter = MouseFilterEnum.Ignore };
        _flash.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(_flash);

        var panel = Ui.Panel(new Color(0.05f, 0.06f, 0.08f, 0.92f));
        Ui.Place(panel, this, 1f, 0f, new Vector2(-440, 20), new Vector2(420, 0));
        panel.AnchorBottom = 1f;
        panel.OffsetBottom = -60;
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        panel.AddChild(scroll);
        _info = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _info.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(_info);

        var title = Ui.Label("STAR MAP", 34, new Color(0.45f, 1f, 0.35f));
        Ui.Place(title, this, 0f, 0f, new Vector2(30, 20), new Vector2(400, 50));
        _footer = Ui.Label("", 16, new Color(0.7f, 0.8f, 0.9f));
        Ui.Place(_footer, this, 0f, 1f, new Vector2(30, -44), new Vector2(1500, 30));
        RefreshAll();
    }

    void BuildScene()
    {
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color(0.005f, 0.005f, 0.02f),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.35f, 0.4f, 0.5f),
            AmbientLightEnergy = 0.5f,
            GlowEnabled = true,
            GlowIntensity = 1f,
            GlowBloom = 0.15f,
        };
        _world.AddChild(new WorldEnvironment { Environment = env });
        _world.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-35, 40, 0), LightEnergy = 1.2f });
        _cam = new Camera3D { Fov = 60, Far = 5000 };
        _world.AddChild(_cam);

        BuildBackgroundStars();
        BuildGalaxyPlane();

        var stalkMesh = new ImmediateMesh();
        var stalkMat = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(0.4f, 0.6f, 0.9f, 0.35f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
        stalkMesh.SurfaceBegin(Mesh.PrimitiveType.Lines, stalkMat);
        foreach (var s in G.Stars)
        {
            // Vertical stalk to the galactic plane plus a base circle, so height reads clearly in 3D.
            var p = s.Position;
            stalkMesh.SurfaceAddVertex(p);
            stalkMesh.SurfaceAddVertex(new Vector3(p.X, 0, p.Z));
            for (int i = 0; i < 12; i++)
            {
                float a0 = i * Mathf.Tau / 12, a1 = (i + 1) * Mathf.Tau / 12;
                stalkMesh.SurfaceAddVertex(new Vector3(p.X + Mathf.Cos(a0) * 3, 0, p.Z + Mathf.Sin(a0) * 3));
                stalkMesh.SurfaceAddVertex(new Vector3(p.X + Mathf.Cos(a1) * 3, 0, p.Z + Mathf.Sin(a1) * 3));
            }
        }
        stalkMesh.SurfaceEnd();
        _world.AddChild(new MeshInstance3D { Mesh = stalkMesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });

        var bugRingMat = new StandardMaterial3D { AlbedoColor = new Color(0.8f, 0.15f, 0.05f), EmissionEnabled = true, Emission = new Color(1f, 0.2f, 0.05f), EmissionEnergyMultiplier = 1.5f };
        foreach (var s in G.Stars)
        {
            var w = G.World(s.Id);
            var node = new Node3D { Position = s.Position };
            _world.AddChild(node);
            node.AddChild(new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = s.Size, Height = s.Size * 2, RadialSegments = 32, Rings = 16 },
                RotationDegrees = new Vector3(0, 0, 20),
            });
            if (w.Faction == FactionId.Bugs)
            {
                // Bug occupation is visible from long range, even on unexplored worlds.
                node.AddChild(new MeshInstance3D
                {
                    Mesh = new TorusMesh { InnerRadius = s.Size * 1.45f, OuterRadius = s.Size * 1.65f, Rings = 32, RingSegments = 8 },
                    MaterialOverride = bugRingMat,
                    RotationDegrees = new Vector3(70, 0, 15),
                });
            }
            var label = new Label3D
            {
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                NoDepthTest = true,
                FixedSize = true,
                PixelSize = 0.0012f,
                FontSize = 30,
                OutlineSize = 8,
                Position = new Vector3(0, s.Size + 4, 0),
            };
            node.AddChild(label);
            _planets.Add(node);
            _labels.Add(label);
        }

        _selRing = MakeRing(new Color(0.4f, 1f, 0.4f));
        _curRing = MakeRing(new Color(1f, 0.8f, 0.3f));
        _route = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        _world.AddChild(_route);

        // The player's ship, with allied escort fighters flying in formation behind it.
        _fleet = new Node3D();
        _world.AddChild(_fleet);
        var hull = Mat.Emissive(new Color(0.75f, 0.8f, 0.85f), 0.6f);
        Mat.Box(_fleet, new Vector3(1.4f, 0.7f, 3.2f), Vector3.Zero, hull);
        Mat.Box(_fleet, new Vector3(4f, 0.12f, 1.2f), new Vector3(0, 0, 0.6f), Mat.Emissive(new Color(0.9f, 0.5f, 0.1f), 1.2f));
        Mat.Sphere(_fleet, 0.35f, new Vector3(0, 0, 1.7f), Mat.Emissive(new Color(0.3f, 0.7f, 1f), 4f));
        _wing = new Ship.EscortWing { Target = _fleet, Spacing = 2.6f, ShipScale = 0.45f, FollowRate = 8f };
        _world.AddChild(_wing);
        var home = new Node3D { Position = HomeShipLevel.MapPosition };
        _world.AddChild(home);
        HomeShipLevel.BuildMapModel(home);
        home.AddChild(new Label3D
        {
            Text = "HOME SHIP", Position = Vector3.Up * 6,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            Modulate = new Color(0.4f, 0.8f, 1f), NoDepthTest = true,
            FontSize = 30, OutlineSize = 6, FixedSize = true, PixelSize = 0.0012f,
        });
        foreach (var ship in G.EnemyShips)
        {
            if (!ship.Boardable || S.DestroyedEnemyShips.Contains(ship.Id)) continue;
            var marker = new Node3D { Position = ship.MapPosition };
            _world.AddChild(marker);
            var model = new Node3D { Scale = Vector3.One * 0.2f };
            marker.AddChild(model);
            Ship.EnemyShip.BuildModel(model, ship);
            marker.AddChild(new Label3D
            {
                Text = ship.Name, Position = new Vector3(0, 5, 0),
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                Modulate = new Color(1f, 0.45f, 0.25f), NoDepthTest = true,
                FontSize = 28, OutlineSize = 6, FixedSize = true, PixelSize = 0.0012f,
            });
            _enemyMarkers.Add(ship.Id, marker);
        }
    }

    /// <summary>Park the fleet just above a position, nose pointed at the target world.</summary>
    void UpdateFleet(Vector3 at, int facing, float dt)
    {
        var pos = at + Vector3.Up * 9f;
        var dir = facing >= 0 ? G.Stars[facing].Position + Vector3.Up * 9f - pos : Vector3.Zero;
        dir.Y = Mathf.Clamp(dir.Y, -dir.Length() * 0.5f, dir.Length() * 0.5f);
        var basis = _fleet.GlobalBasis;
        if (dir.LengthSquared() > 1f)
            basis = basis.Slerp(Basis.LookingAt(dir.Normalized(), Vector3.Up), Mathf.Min(1f, dt * 5f));
        _fleet.GlobalTransform = new Transform3D(basis.Orthonormalized(), pos);
    }

    Node3D MakeRing(Color c)
    {
        var root = new Node3D();
        _world.AddChild(root);
        root.AddChild(new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 0.92f, OuterRadius = 1f, Rings = 48, RingSegments = 6 },
            MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = c, NoDepthTest = true },
            RotationDegrees = new Vector3(90, 0, 0),
        });
        return root;
    }

    void BuildBackgroundStars()
    {
        var rng = Rng.Create(S.Seed, 404);
        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = new SphereMesh { Radius = 2f, Height = 4f, RadialSegments = 4, Rings = 2 },
        };
        mm.InstanceCount = 1500;
        for (int i = 0; i < mm.InstanceCount; i++)
        {
            var dir = new Vector3(rng.Randfn(), rng.Randfn(), rng.Randfn()).Normalized();
            float scale = rng.RandfRange(0.4f, 1.6f);
            mm.SetInstanceTransform(i, new Transform3D(Basis.Identity.Scaled(Vector3.One * scale), dir * rng.RandfRange(1800, 2600)));
            mm.SetInstanceColor(i, new Color(1, 1, 1).Lerp(new Color(0.6f, 0.7f, 1f), rng.Randf()) * rng.RandfRange(0.4f, 1f));
        }
        _world.AddChild(new MultiMeshInstance3D
        {
            Multimesh = mm,
            MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    void BuildGalaxyPlane()
    {
        var mesh = new ImmediateMesh();
        var mat = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(0.25f, 0.45f, 0.8f, 0.18f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
        mesh.SurfaceBegin(Mesh.PrimitiveType.Lines, mat);
        float r = Galaxy.Radius + 30f;
        for (int ring = 1; ring <= 4; ring++)
        {
            float rr = r * ring / 4f;
            for (int i = 0; i < 64; i++)
            {
                float a0 = i * Mathf.Tau / 64, a1 = (i + 1) * Mathf.Tau / 64;
                mesh.SurfaceAddVertex(new Vector3(Mathf.Cos(a0) * rr, 0, Mathf.Sin(a0) * rr));
                mesh.SurfaceAddVertex(new Vector3(Mathf.Cos(a1) * rr, 0, Mathf.Sin(a1) * rr));
            }
        }
        for (int i = 0; i < 12; i++)
        {
            float a = i * Mathf.Tau / 12;
            mesh.SurfaceAddVertex(Vector3.Zero);
            mesh.SurfaceAddVertex(new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r));
        }
        mesh.SurfaceEnd();
        _world.AddChild(new MeshInstance3D { Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }

    public override void _Process(double delta)
    {
        if (_cam == null) return;
        float dt = (float)delta;
        if (_warpT < 0)
        {
            var pan = Input.GetVector("move_left", "move_right", "move_forward", "move_back");
            float up = (Input.IsActionPressed("jump") ? 1f : 0f) - (Input.IsActionPressed("crouch") ? 1f : 0f);
            if (pan != Vector2.Zero || up != 0)
            {
                var fwd = new Vector3(-Mathf.Sin(_yaw), 0, -Mathf.Cos(_yaw));
                var right = new Vector3(Mathf.Cos(_yaw), 0, -Mathf.Sin(_yaw));
                _focusTarget += (right * pan.X - fwd * pan.Y + Vector3.Up * up) * _dist * 0.9f * dt;
                _focusTarget = _focusTarget.Clamp(new Vector3(-500, -200, -500), new Vector3(500, 200, 500));
            }
        }
        else
        {
            _warpT += dt;
            float t = Mathf.SmoothStep(0, 1, Mathf.Clamp(_warpT / 1.6f, 0, 1));
            _focusTarget = G.Stars[S.CurrentStar].Position.Lerp(G.Stars[_warpTarget].Position, t);
            float pulse = Mathf.Sin(Mathf.Clamp(_warpT / 1.8f, 0, 1) * Mathf.Pi);
            _cam.Fov = 60 + 45 * pulse;
            _flash.Color = new Color(0.8f, 0.9f, 1f, pulse * 0.35f);
            if (_warpT >= 1.8f) FinishWarp();
        }

        _focus = _focus.Lerp(_focusTarget, Mathf.Min(1, dt * 6f));
        _dist = Mathf.Lerp(_dist, _distTarget, Mathf.Min(1, dt * 8f));
        UpdateCamera();

        float time = Time.GetTicksMsec() / 1000f;
        foreach (var p in _planets) p.GetChild<Node3D>(0).RotateY(dt * 0.3f);
        if (_homeSelected)
        {
            _selRing.Visible = true;
            _selRing.GlobalTransform = new Transform3D(_cam.GlobalBasis.Scaled(Vector3.One * 12f), HomeShipLevel.MapPosition);
        }
        else if (_selectedShip >= 0)
        {
            _selRing.Visible = true;
            _selRing.GlobalTransform = new Transform3D(_cam.GlobalBasis.Scaled(Vector3.One * 8f),
                G.EnemyShips[_selectedShip].MapPosition);
        }
        else PlaceRing(_selRing, _selected, 1.6f);
        PlaceRing(_curRing, S.CurrentStar, 2.0f + Mathf.Sin(time * 3f) * 0.1f);
        if (_warpT >= 0)
        {
            float t = Mathf.SmoothStep(0, 1, Mathf.Clamp(_warpT / 1.6f, 0, 1));
            UpdateFleet(G.Stars[S.CurrentStar].Position.Lerp(G.Stars[_warpTarget].Position, t), _warpTarget, dt);
        }
        else UpdateFleet(G.Stars[S.CurrentStar].Position, _selected != S.CurrentStar ? _selected : -1, dt);

        _footer.Text = $"Score {S.Score:0.#}   |   Seed {S.Seed}   |   Worlds {G.Stars.Count}   |   Bug-occupied {Galaxy.BugWorldCount}   |   Squad {S.TotalTroops}   |   Hull {S.ShipHull:0}/{S.ShipMaxHull:0}   |   Rotate: right-drag   Pan: WASD, Space/Ctrl   Zoom: wheel";
    }

    void UpdateCamera()
    {
        var basis = new Basis(Vector3.Up, _yaw) * new Basis(Vector3.Right, _pitch);
        _cam.GlobalTransform = new Transform3D(basis, _focus + basis * new Vector3(0, 0, _dist));
    }

    void PlaceRing(Node3D ring, int id, float scaleMul)
    {
        ring.Visible = id >= 0;
        if (id < 0) return;
        var s = G.Stars[id];
        // Face the camera so the ring always reads as a circle.
        ring.GlobalTransform = new Transform3D(_cam.GlobalBasis.Scaled(Vector3.One * s.Size * scaleMul), s.Position);
    }

    public override void _GuiInput(InputEvent e)
    {
        if (_warpT >= 0 || _cam == null) return;
        if (e is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex is MouseButton.Right or MouseButton.Middle) _dragging = mb.Pressed;
            if (mb.Pressed)
            {
                if (mb.ButtonIndex == MouseButton.WheelUp) _distTarget = Mathf.Max(_distTarget / 1.15f, 30f);
                else if (mb.ButtonIndex == MouseButton.WheelDown) _distTarget = Mathf.Min(_distTarget * 1.15f, 1100f);
                else if (mb.ButtonIndex == MouseButton.Left) SelectAt(mb.Position, mb.DoubleClick);
            }
        }
        if (e is InputEventMouseMotion mm && _dragging)
        {
            _yaw -= mm.Relative.X * 0.006f;
            _pitch = Mathf.Clamp(_pitch - mm.Relative.Y * 0.006f, -1.45f, 1.45f);
        }
    }

    void SelectAt(Vector2 screen, bool doubleClick)
    {
        int best = -1;
        float bestD = float.MaxValue;
        foreach (var s in G.Stars)
        {
            if (_cam.IsPositionBehind(s.Position)) continue;
            var sp = _cam.UnprojectPosition(s.Position);
            float radiusPx = Mathf.Max(18f, (_cam.UnprojectPosition(s.Position + _cam.GlobalBasis.X * s.Size) - sp).Length() * 1.3f);
            float d = sp.DistanceTo(screen);
            if (d < radiusPx && d < bestD) { bestD = d; best = s.Id; }
        }
        int bestShip = -1;
        foreach (var pair in _enemyMarkers)
        {
            var position = pair.Value.GlobalPosition;
            if (_cam.IsPositionBehind(position)) continue;
            float distance = _cam.UnprojectPosition(position).DistanceTo(screen);
            float radius = Mathf.Max(18f, (_cam.UnprojectPosition(position + _cam.GlobalBasis.X * 6f) -
                _cam.UnprojectPosition(position)).Length());
            if (distance < radius && distance < bestD)
            {
                bestD = distance;
                bestShip = pair.Key;
            }
        }
        var homePosition = HomeShipLevel.MapPosition;
        bool homeHit = false;
        if (!_cam.IsPositionBehind(homePosition))
        {
            var projected = _cam.UnprojectPosition(homePosition);
            float distance = projected.DistanceTo(screen);
            float radius = Mathf.Max(22f, (_cam.UnprojectPosition(homePosition + _cam.GlobalBasis.X * 8f) - projected).Length());
            homeHit = distance < radius && distance < bestD;
        }
        if (homeHit)
        {
            SelectHomeShip(doubleClick);
            return;
        }
        if (best < 0 && bestShip < 0) return;
        _homeSelected = false;
        _selectedShip = bestShip;
        _selected = bestShip >= 0 ? G.EnemyShips[bestShip].Star : best;
        if (doubleClick) _focusTarget = bestShip >= 0 ? G.EnemyShips[bestShip].MapPosition : G.Stars[best].Position;
        Sfx.Play2D(this, "ui", -6f);
        RefreshAll();
    }

    void SelectHomeShip(bool center)
    {
        if (_warpT >= 0) return;
        _homeSelected = true;
        _selected = -1;
        _selectedShip = -1;
        if (center) _focusTarget = HomeShipLevel.MapPosition;
        Sfx.Play2D(this, "ui", -6f);
        RefreshAll();
    }

    void RefreshAll()
    {
        RefreshPlanets();
        RefreshRoute();
        RefreshPanel();
    }

    void RefreshPlanets()
    {
        foreach (var s in G.Stars)
        {
            var w = G.World(s.Id);
            bool explored = S.IsExplored(s.Id);
            var planet = _planets[s.Id].GetChild<MeshInstance3D>(0);
            planet.MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = explored ? Galaxy.BiomeColor(w.Biome) : new Color(0.22f, 0.24f, 0.3f),
                Roughness = 0.8f,
                EmissionEnabled = true,
                Emission = explored ? Galaxy.BiomeColor(w.Biome) * 0.15f : new Color(0.05f, 0.06f, 0.08f),
            };
            var label = _labels[s.Id];
            label.Visible = explored;
            if (explored)
            {
                var rec = S.Worlds.TryGetValue($"{w.Star}_{w.Index}", out var r) ? r : null;
                label.Text = w.Name;
                label.Modulate = RelColor(Galaxy.GetRelationship(w, rec));
            }
        }
    }

    void RefreshRoute()
    {
        if (!_homeSelected && (_selected < 0 || (_selected == S.CurrentStar && _selectedShip < 0))) { _route.Mesh = null; return; }
        var a = G.Stars[S.CurrentStar].Position;
        var b = _homeSelected ? HomeShipLevel.MapPosition
            : _selectedShip >= 0 ? G.EnemyShips[_selectedShip].MapPosition : G.Stars[_selected].Position;
        var mesh = new ImmediateMesh();
        var mat = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(0.4f, 1f, 0.4f), NoDepthTest = true };
        mesh.SurfaceBegin(Mesh.PrimitiveType.Lines, mat);
        const int dashes = 24;
        for (int i = 0; i < dashes; i++)
        {
            mesh.SurfaceAddVertex(a.Lerp(b, (float)i / dashes));
            mesh.SurfaceAddVertex(a.Lerp(b, (i + 0.55f) / dashes));
        }
        mesh.SurfaceEnd();
        _route.Mesh = mesh;
    }

    void RefreshPanel()
    {
        foreach (var c in _info.GetChildren()) c.QueueFree();
        if (_homeSelected)
        {
            _info.AddChild(Ui.Label("HOME SHIP", 28, new Color(0.4f, 0.8f, 1f)));
            var description = Ui.Label("Safe haven: no bugs. Trade score for ammunition, hull repairs and health melons.", 18);
            description.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _info.AddChild(description);
            _info.AddChild(Ui.Label($"Score: {S.Score:0.#} | Melons: {S.HealthMelons}", 18));
            _info.AddChild(Ui.Button("Dock at home ship", () => Main.I.VisitHomeShip(), 20, 360));
            _info.AddChild(Ui.Button("Center view", () => _focusTarget = HomeShipLevel.MapPosition, 16, 360));
            _info.AddChild(Ui.Button("Save Game", () => Main.I.SaveGame(false), 16, 360));
            return;
        }
        _info.AddChild(Ui.Button("Home ship (safe haven)", () => SelectHomeShip(true), 18, 360));
        if (_selectedShip >= 0)
        {
            var ship = G.EnemyShips[_selectedShip];
            _info.AddChild(Ui.Label($"ENEMY {ship.Name.ToUpper()}", 26, new Color(1f, 0.45f, 0.25f)));
            _info.AddChild(Ui.Label($"Strength rank: {ship.Rank}/5 | Hull: {ship.Hull:0}", 16));
            var description = Ui.Label("Teleport your ship into the nearby space battle. Approach the enemy ship to board it, defeat its crew and destabilize its reactor.", 16);
            description.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _info.AddChild(description);
            int id = ship.Id;
            _info.AddChild(Ui.Button("Teleport to battle", () => Main.I.EnterSpaceBattle(id), 20, 360));
            _info.AddChild(Ui.Button("Center view", () => _focusTarget = ship.MapPosition, 16, 360));
            _info.AddChild(Ui.Button("Save Game", () => Main.I.SaveGame(false), 16, 360));
            return;
        }
        if (_selected < 0) return;
        var star = G.Stars[_selected];
        var w = G.World(star.Id);
        bool explored = S.IsExplored(star.Id);
        bool here = star.Id == S.CurrentStar;

        _info.AddChild(Ui.Label(explored ? w.Name : "Uncharted World", 28, explored ? Colors.White : new Color(0.6f, 0.6f, 0.7f)));
        if (here) _info.AddChild(Ui.Label("Your ship is in orbit here.", 16, new Color(0.5f, 1f, 0.5f)));
        _info.AddChild(Ui.Label($"Distance: {G.Stars[S.CurrentStar].Position.DistanceTo(star.Position):0} ly", 16, new Color(0.7f, 0.8f, 0.9f)));
        if (!explored)
        {
            var l = Ui.Label(w.Faction == FactionId.Bugs
                ? "Long-range scan: BUG HIVE SIGNATURES DETECTED. No other data."
                : "No data. Travel here to chart this world.", 16,
                w.Faction == FactionId.Bugs ? new Color(1f, 0.45f, 0.3f) : new Color(0.7f, 0.7f, 0.8f));
            l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _info.AddChild(l);
        }
        else
        {
            var rec = S.Worlds.TryGetValue($"{w.Star}_{w.Index}", out var r) ? r : null;
            var rel = Galaxy.GetRelationship(w, rec);
            _info.AddChild(new HSeparator());
            _info.AddChild(Ui.Label($"Biome: {w.Biome}   Threat: {new string('*', w.Threat)}", 16));
            _info.AddChild(Ui.Label($"Occupied by: {Galaxy.FactionName(w.Faction)}", 16));
            _info.AddChild(Ui.Label($"Status: {rel}{(rec != null && rec.Visited ? "   (visited)" : "")}", 16, RelColor(rel)));
            if (w.Faction != FactionId.Bugs && S.AlliedFactions.Contains((int)w.Faction) && rel == Relationship.Allied)
            {
                var l = Ui.Label(rec != null && rec.TroopsJoined ? "Their fighters already fly with you." : "Allied species: they will trust you on arrival and their fighters will join you.", 15, new Color(0.5f, 1f, 0.5f));
                l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                _info.AddChild(l);
            }
            if (rec != null && rec.ClearedOutposts.Count > 0) _info.AddChild(Ui.Label($"Bug outposts cleared: {rec.ClearedOutposts.Count}", 16, new Color(1f, 0.8f, 0.4f)));
            if (here) _info.AddChild(Ui.Button($"Land on {w.Name}", () => Main.I.LandOn(w.Star, w.Index, false), 18, 360));
            foreach (var ship in G.EnemyShips)
            {
                if (ship.Star != star.Id || S.DestroyedEnemyShips.Contains(ship.Id)) continue;
                int id = ship.Id;
                _info.AddChild(Ui.Button($"Battle: {ship.Name}", () => Main.I.EnterSpaceBattle(id), 16, 360));
            }
        }
        if (!here)
        {
            _info.AddChild(new HSeparator());
            int target = star.Id;
            _info.AddChild(Ui.Button("Travel", () => StartWarp(target), 20, 360));
        }
        _info.AddChild(new HSeparator());
        _info.AddChild(Ui.Button("Center view", () => _focusTarget = G.Stars[_selected].Position, 16, 360));
        _info.AddChild(Ui.Button("Save Game", () => Main.I.SaveGame(false), 16, 360));
    }

    static Color RelColor(Relationship r) => r switch
    {
        Relationship.Allied => new Color(0.4f, 1f, 0.4f),
        Relationship.Hostile => new Color(1f, 0.4f, 0.3f),
        _ => new Color(1f, 0.9f, 0.4f),
    };

    void StartWarp(int target)
    {
        _warpTarget = target;
        _warpT = 0f;
        Sfx.Play2D(this, "warp", -2f);
        foreach (var c in _info.GetChildren()) c.QueueFree();
        _info.AddChild(Ui.Label("Traveling...", 26, new Color(0.6f, 0.8f, 1f)));
    }

    void FinishWarp()
    {
        _warpT = -1f;
        _cam.Fov = 60;
        _flash.Color = new Color(0.8f, 0.9f, 1f, 0f);
        S.CurrentStar = _warpTarget;
        S.MarkExplored(_warpTarget);
        _selected = _warpTarget;
        _selectedShip = -1;
        _homeSelected = false;
        _focusTarget = G.Stars[_warpTarget].Position;
        S.Save();
        RefreshAll();
    }
}
