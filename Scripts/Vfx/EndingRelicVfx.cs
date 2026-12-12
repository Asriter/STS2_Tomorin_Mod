using Godot;
using MegaCrit.Sts2.Core.Nodes;

namespace STS2_Tomorin_Mod.Vfx;

/// <summary>Draws a short transition over a live relic icon and releases it when the slot leaves the tree.</summary>
internal sealed partial class EndingRelicVfx : Node2D
{
    private const double SweepSeconds = 0.50;
    private const double BreakSeconds = 0.66;

    private static readonly Vector2[] FragmentDirections =
    [
        new(-0.28f, -0.14f), new(-0.17f, 0.26f), new(0.09f, -0.31f),
        new(0.20f, 0.18f), new(0.30f, -0.11f)
    ];

    private static Shader? _shader;

    private readonly TaskCompletionSource _completion = new();
    private Control _icon = null!;
    private Texture2D _previous = null!;
    private Texture2D _replacement = null!;
    private TextureRect _art = null!;
    private ShaderMaterial _material = null!;
    private bool _breaking;
    private bool _suppressedIcon;
    private float _originalAlpha;
    private float _progress;
    private ulong _start;

    internal static Task PlayUpgrade(Control icon, Texture2D previous, Texture2D replacement) =>
        Play(icon, previous, replacement, breaking: false);

    internal static Task PlayBreak(Control icon, Texture2D previous, Texture2D replacement) =>
        Play(icon, previous, replacement, breaking: true);

    private static Task Play(Control icon, Texture2D previous, Texture2D replacement, bool breaking)
    {
        if (!GodotObject.IsInstanceValid(icon) || icon.IsQueuedForDeletion() || !icon.IsInsideTree() || !icon.IsVisibleInTree() ||
            !GodotObject.IsInstanceValid(previous) || !GodotObject.IsInstanceValid(replacement) ||
            icon.Size.X <= 0 || icon.Size.Y <= 0)
        {
            return Task.CompletedTask;
        }

        foreach (Node child in icon.GetChildren())
        {
            if (child is EndingRelicVfx active && !active.IsQueuedForDeletion())
            {
                return active._completion.Task;
            }
        }

        var effect = new EndingRelicVfx
        {
            Name = nameof(EndingRelicVfx),
            ProcessMode = ProcessModeEnum.Always,
            ZIndex = 3,
            _icon = icon,
            _previous = previous,
            _replacement = replacement,
            _breaking = breaking
        };
        icon.AddChild(effect);
        if (!effect.IsInsideTree())
        {
            effect.Free();
            return Task.CompletedTask;
        }
        return effect._completion.Task;
    }

    public override void _Ready()
    {
        _material = new ShaderMaterial { Shader = _shader ??= new Shader { Code = IconShader } };
        _material.SetShaderParameter("replacement", _replacement);
        _material.SetShaderParameter("breaking", _breaking);
        _art = new TextureRect
        {
            Texture = _previous,
            Material = _material,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = (_icon as TextureRect)?.StretchMode ?? TextureRect.StretchModeEnum.KeepAspectCentered,
            Size = _icon.Size,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ZIndex = -1
        };
        AddChild(_art);

        // SelfModulate masks the native icon without also hiding its animation child or hit area.
        Color modulation = _icon.SelfModulate;
        _originalAlpha = modulation.A;
        modulation.A = 0;
        _icon.SelfModulate = modulation;
        _suppressedIcon = true;
        _start = Time.GetTicksUsec();
    }

    public override void _Process(double delta)
    {
        // 首位成员在地图切入战斗时登场，等房间揭开再推进碎裂动画。
        if (_breaking && _progress == 0 && _icon.IsVisibleInTree() &&
            NGame.Instance?.Transition?.InTransition == true)
        {
            _start = Time.GetTicksUsec();
            return;
        }

        double elapsed = (Time.GetTicksUsec() - _start) / 1_000_000.0;
        _progress = (float)Math.Min(1.0, elapsed / (_breaking ? BreakSeconds : SweepSeconds));
        if (_progress >= 1 || !_icon.IsVisibleInTree())
        {
            Visible = false;
            RestoreIcon();
            QueueFree();
            _completion.TrySetResult();
            return;
        }

        _art.Size = _icon.Size;
        _material.SetShaderParameter("progress", _progress);
        if (_breaking) QueueRedraw();
    }

    public override void _ExitTree()
    {
        RestoreIcon();
        _completion.TrySetResult();
    }

    private void RestoreIcon()
    {
        if (!_suppressedIcon || !GodotObject.IsInstanceValid(_icon)) return;

        _suppressedIcon = false;
        Color modulation = _icon.SelfModulate;
        if (modulation.A == 0)
        {
            modulation.A = _originalAlpha;
            _icon.SelfModulate = modulation;
        }
    }

    private float IconExtent => Mathf.Min(_icon.Size.X, _icon.Size.Y);

    public override void _Draw()
    {
        if (!_breaking) return;

        float extent = IconExtent;
        Vector2 center = _icon.Size * 0.5f;
        DrawCrescent(center, extent);
        DrawFragments(center, extent);
    }

    private void DrawCrescent(Vector2 center, float extent)
    {
        if (_progress is < 0.18f or >= 0.49f) return;

        float head = Mathf.SmoothStep(0.18f, 0.35f, _progress);
        float tail = Mathf.SmoothStep(0.29f, 0.49f, _progress);
        float fade = 1 - Mathf.SmoothStep(0.34f, 0.49f, _progress);
        Vector2 start = center + new Vector2(-0.52f, -0.39f) * extent;
        Vector2 turn = center + new Vector2(-0.32f, -0.04f) * extent;
        Vector2 end = center + new Vector2(0.48f, 0.17f) * extent;
        DrawCrescentBand(start, turn, end, tail, head, extent * 0.08f, new Color(0.54f, 0.22f, 0.96f, 0.24f * fade));
        DrawCrescentBand(start, turn, end, tail, head, extent * 0.055f, new Color(0.69f, 0.42f, 1, 0.86f * fade));
        DrawCrescentBand(start, turn, end, tail, head, extent * 0.023f, new Color(0.99f, 0.90f, 1, fade));
    }

    private void DrawCrescentBand(Vector2 start, Vector2 turn, Vector2 end, float tail, float head, float width, Color color)
    {
        const int samples = 13;
        var vertices = new Vector2[samples * 2];
        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)(samples - 1);
            float along = Mathf.Lerp(tail, head, t);
            Vector2 center = Curve(start, turn, end, along);
            Vector2 normal = (turn - start).Lerp(end - turn, along).Orthogonal().Normalized();
            float taper = 0.025f + 0.975f * Mathf.Sin(Mathf.Pi * t);
            Vector2 rim = normal * (width * taper);
            vertices[i] = center - rim * 0.48f;
            vertices[vertices.Length - 1 - i] = center + rim;
        }

        if (head - tail > 0.01f) DrawColoredPolygon(vertices, color);
    }

    private void DrawFragments(Vector2 center, float extent)
    {
        if (_progress is < 0.30f or >= 0.91f) return;

        float outward = Mathf.SmoothStep(0.30f, 0.53f, _progress);
        float inward = Mathf.SmoothStep(0.53f, 0.91f, _progress);
        float opacity = Mathf.SmoothStep(0.30f, 0.38f, _progress) * (1 - Mathf.SmoothStep(0.73f, 0.91f, _progress));
        for (int i = 0; i < FragmentDirections.Length; i++)
        {
            Vector2 direction = FragmentDirections[i] * extent;
            Vector2 atCut = center + new Vector2((i - 2) * 0.036f, (i - 2) * 0.014f) * extent;
            Vector2 apex = atCut + direction * outward;
            Vector2 turn = center + direction * 0.65f + direction.Orthogonal() * 0.70f;
            Vector2 position = Curve(apex, turn, center, inward);
            if (inward > 0)
            {
                Vector2 wake = Curve(apex, turn, center, Mathf.Max(0, inward - 0.16f));
                DrawLine(wake, position, new Color(0.62f, 0.33f, 0.97f, opacity * 0.62f), Mathf.Max(0.6f, extent * 0.021f), true);
            }

            float size = extent * Mathf.Lerp(0.040f, 0.018f, inward);
            Vector2 point = Vector2.Right.Rotated(i * 1.8f + outward * 1.3f + inward * 2.2f) * size;
            Color color = i % 2 == 0 ? new Color(0.84f, 0.65f, 1, opacity) : new Color(1, 0.78f, 0.59f, opacity);
            DrawColoredPolygon([position + point, position - point * 0.55f, position + point.Orthogonal() * 0.57f], color);
        }
    }

    private static Vector2 Curve(Vector2 start, Vector2 turn, Vector2 end, float t) =>
        start.Lerp(turn, t).Lerp(turn.Lerp(end, t), t);

    private const string IconShader = """
        shader_type canvas_item;
        render_mode unshaded;

        uniform sampler2D replacement : source_color, filter_linear, repeat_disable;
        uniform bool breaking = false;
        uniform float progress = 0.0;
        varying vec4 inherited_color;

        void vertex() {
            inherited_color = COLOR;
        }

        float inside_art(vec2 uv) {
            vec2 safe = step(vec2(0.0), uv) * step(uv, vec2(1.0));
            return safe.x * safe.y;
        }

        vec4 toned(vec4 art, vec3 tint, float amount) {
            float lightness = dot(art.rgb, vec3(0.2126, 0.7152, 0.0722));
            art.rgb = mix(art.rgb, tint * lightness, amount);
            return art;
        }

        void fragment() {
            vec4 prior = texture(TEXTURE, UV);
            vec4 next = texture(replacement, UV);
            vec4 art;
            if (!breaking) {
                float coordinate = dot(UV - vec2(0.5), vec2(0.55, -1.0)) + 0.5;
                float front = mix(-0.30, 1.31, smoothstep(0.04, 0.85, progress));
                float revealed = 1.0 - smoothstep(front - 0.025, front + 0.025, coordinate);
                float gleam = 1.0 - smoothstep(0.014, 0.075, abs(coordinate - front));
                vec4 dim = toned(prior, vec3(0.62, 0.68, 0.68), 0.80);
                dim.a *= 0.72;
                art = mix(dim, next, revealed);
                art.rgb = mix(art.rgb, vec3(1.0, 0.90, 0.62), gleam * 0.93);
            } else {
                float split = smoothstep(0.29, 0.51, progress);
                vec2 upper_uv = UV - vec2(0.066, -0.075) * split;
                vec2 lower_uv = UV - vec2(-0.062, 0.080) * split;
                float upper_distance = upper_uv.y - (0.39 + 0.24 * upper_uv.x);
                float lower_distance = lower_uv.y - (0.39 + 0.24 * lower_uv.x);
                vec4 upper = texture(TEXTURE, upper_uv);
                vec4 lower = texture(TEXTURE, lower_uv);
                upper.a *= (1.0 - step(0.0, upper_distance)) * inside_art(upper_uv);
                lower.a *= step(0.0, lower_distance) * inside_art(lower_uv);
                prior = upper.a > 0.0 ? upper : lower;
                prior = toned(prior, vec3(0.78, 0.66, 0.94), 0.73);
                float scar = min(abs(upper_distance), abs(lower_distance));
                float edge = (1.0 - smoothstep(0.006, 0.040, scar)) * split;
                prior.rgb = mix(prior.rgb, vec3(0.88, 0.62, 1.0), edge);
                art = mix(prior, next, smoothstep(0.53, 0.87, progress));
            }
            COLOR = art * inherited_color;
        }
        """;
}
