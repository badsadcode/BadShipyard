namespace BadShipyard.Rendering;

internal static class Shaders
{
    public const string ObjectVertex = """
        layout(location=0) in vec3 aPosition; layout(location=1) in vec3 aNormal; layout(location=2) in vec2 aUv; layout(location=3) in vec4 aColor;
        layout(location=4) in vec3 aMove; layout(location=5) in vec3 aTurn;
        uniform mat4 uViewProjection; uniform mat4 uPart; uniform mat4 uShip; uniform float uFill;
        out vec3 vWorld; out vec3 vShip; out vec3 vNormal; out vec2 vUv; out vec3 vColor;
        void main() {
            vec4 ship = uPart * vec4(aPosition + aMove * uFill, 1.0);
            vec4 world = uShip * ship;
            vShip = ship.xyz; vWorld = world.xyz; vUv = aUv; vColor = aColor.rgb;
            // Sails are squeezed when they come down, so directions need the inverse of the scale.
            mat3 m = mat3(uPart);
            vec3 s = vec3(dot(m[0], m[0]), dot(m[1], m[1]), dot(m[2], m[2]));
            vNormal = mat3(uShip) * (m * ((aNormal + aTurn * uFill) / s));
            gl_Position = uViewProjection * world;
        }
        """;

    private const string Common = """
        uniform highp sampler2DShadow uShadow; uniform mat4 uLight; uniform vec3 uSun; uniform vec3 uEye; uniform float uTexel;
        float shadow(vec3 at, vec3 n) {
            vec4 p = uLight * vec4(at + n * uTexel * 2.0, 1.0);
            vec3 s = p.xyz * 0.5 + 0.5;
            if (s.x < 0.0 || s.y < 0.0 || s.x > 1.0 || s.y > 1.0 || s.z > 1.0) return 1.0;
            vec2 step = 1.0 / vec2(textureSize(uShadow, 0));
            float sum = 0.0; // Less bias and sails ripple; twice as much and the sun shines through a cabin roof.
            for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) sum += texture(uShadow, vec3(s.xy + vec2(x, y) * step * 1.3, s.z - 0.00025));
            return sum / 9.0;
        }
        vec3 sky(vec3 ray) {
            float up = clamp(ray.y, 0.0, 1.0);
            vec3 c = mix(vec3(0.58, 0.73, 0.84), vec3(0.13, 0.33, 0.62), pow(up, 0.6));
            c = mix(c, vec3(0.95, 0.86, 0.70), 0.28 * exp(-up * 14.0));
            float s = max(dot(ray, uSun), 0.0);
            return c + vec3(1.0, 0.85, 0.6) * (0.20 * pow(s, 24.0) + 3.0 * smoothstep(0.9993, 0.9997, s));
        }
        vec3 finish(vec3 c) {
            c = c * (1.0 + c * 0.10) / (1.0 + c * 0.50);
            return pow(clamp(c * 1.24, 0.0, 1.0), vec3(1.0 / 2.2));
        }
        """;

    public const string ObjectFragment = "in vec3 vWorld; in vec3 vShip; in vec3 vNormal; in vec2 vUv; in vec3 vColor;\n" + Common + """

        uniform sampler2D uTexture; uniform sampler2D uNormal; uniform int uMode; uniform int uCloth; uniform vec3 uTint;
        uniform vec4 uClipA; uniform vec4 uClipB; uniform vec3 uRoomMin; uniform vec3 uRoomMax; uniform vec3 uLamp; uniform float uFade; uniform int uPlain;
        out vec4 oColor;
        void main() {
            if (dot(uClipA, vec4(vShip, 1.0)) < 0.0 || dot(uClipB, vec4(vShip, 1.0)) < 0.0) discard;
            if (uMode == 1) { oColor = vec4(uTint, 1.0); return; }
            vec3 n = normalize(vNormal);
            // The inside of a cut
            if (uCloth == 0 && !gl_FrontFacing) { oColor = vec4(finish(vColor * 0.10 + vec3(0.055, 0.045, 0.038)), 1.0); return; }
            if (uCloth == 1 && !gl_FrontFacing) n = -n;
            vec3 albedo = vColor * uTint;
            if (uPlain == 0) {
                albedo *= texture(uTexture, vUv).rgb;
                vec3 dx = dFdx(vWorld), dy = dFdy(vWorld); vec2 tx = dFdx(vUv), ty = dFdy(vUv);
                vec3 t = dx * ty.y - dy * tx.y, b = dy * tx.x - dx * ty.x;
                float size = max(dot(t, t), dot(b, b));
                if (size > 1e-20) {
                    float d = sign(tx.x * ty.y - tx.y * ty.x), k = inversesqrt(size);
                    vec3 bump = texture(uNormal, vUv).xyz * 2.0 - 1.0;
                    n = normalize(n * bump.z + (t * bump.x - b * bump.y) * d * k * 0.9);
                }
            }
            float lit = shadow(vWorld, normalize(vNormal)), sun = max(dot(n, uSun), 0.0) * lit;
            // Light shines through a sail from behind.
            if (uCloth == 1) sun = max(sun, max(dot(-n, uSun), 0.0) * 0.55);
            vec3 ambient = mix(vec3(0.20, 0.25, 0.28), vec3(0.42, 0.52, 0.64), n.y * 0.5 + 0.5) + vec3(0.10, 0.08, 0.05) * max(-n.y, 0.0);
            bool room = all(greaterThan(vShip, uRoomMin)) && all(lessThan(vShip, uRoomMax));
            vec3 light = ambient * (room ? 0.62 : 1.0) + vec3(1.62, 1.44, 1.18) * sun;
            if (room) {
                vec3 to = uLamp - vShip; float far = length(to);
                light += vec3(1.0, 0.62, 0.30) * (0.35 + 0.65 * max(dot(n, to / far), 0.0)) * 0.9 / (0.6 + far * far * uFade);
            }
            vec3 h = normalize(uSun + normalize(uEye - vWorld));
            vec3 color = albedo * light + vec3(0.10) * pow(max(dot(n, h), 0.0), 34.0) * lit * float(1 - uCloth);
            oColor = vec4(finish(color), 1.0);
        }
        """;

    public const string DepthFragment = """
        in vec3 vShip; uniform vec4 uClipA; uniform vec4 uClipB;
        void main() { if (dot(uClipA, vec4(vShip, 1.0)) < 0.0 || dot(uClipB, vec4(vShip, 1.0)) < 0.0) discard; }
        """;

    public const string SkyVertex = """
        out vec2 vAt;
        void main() { vAt = vec2(float((gl_VertexID << 1) & 2), float(gl_VertexID & 2)) * 2.0 - 1.0; gl_Position = vec4(vAt, 1.0, 1.0); }
        """;

    public const string SkyFragment = "in vec2 vAt;\n" + Common + """

        uniform mat4 uInverse; out vec4 oColor;
        void main() {
            vec4 far = uInverse * vec4(vAt, 1.0, 1.0);
            vec3 ray = normalize(far.xyz / far.w - uEye);
            vec3 c = ray.y >= 0.0 ? sky(ray) : mix(sky(vec3(ray.x, 0.0, ray.z)), vec3(0.05, 0.13, 0.15), clamp(-ray.y * 5.0, 0.0, 1.0));
            oColor = vec4(finish(c), 1.0);
        }
        """;

    public const string WaterVertex = """
        layout(location=0) in vec2 aAt;
        uniform mat4 uViewProjection; uniform vec4 uWaves[4]; uniform float uTime; uniform float uStrength; uniform vec2 uCentre;
        out vec3 vWorld; out vec2 vSlope;
        void main() {
            vec2 at = aAt + uCentre; float y = 0.0; vec2 slope = vec2(0.0);
            for (int i = 0; i < 4; i++) {
                float k = 6.2831853 / uWaves[i].z, a = k * dot(uWaves[i].xy, at) - sqrt(9.81 * k) * uTime;
                y += uWaves[i].w * sin(a); slope += uWaves[i].xy * k * uWaves[i].w * cos(a);
            }
            float calm = uStrength * exp(-length(aAt) / 220.0);
            vWorld = vec3(at.x, y * calm, at.y); vSlope = slope * calm;
            gl_Position = uViewProjection * vec4(vWorld, 1.0);
        }
        """;

    /// <summary>The beach a wreck lies on: flat around it, low dunes further out.</summary>
    public const string SandVertex = """
        layout(location=0) in vec2 aAt;
        uniform mat4 uViewProjection; uniform vec2 uCentre; uniform float uReach;
        out vec3 vWorld;
        void main() {
            vec2 at = aAt + uCentre;
            float away = length(aAt), dune = smoothstep(uReach, uReach * 4.0, away) * (0.5 + 0.5 * sin(at.x * 0.09 + 1.3 * sin(at.y * 0.05)) * cos(at.y * 0.07));
            vWorld = vec3(at.x, dune * uReach * 0.12, at.y);
            gl_Position = uViewProjection * vec4(vWorld, 1.0);
        }
        """;

    public const string SandFragment = "in vec3 vWorld;\n" + Common + """

        out vec4 oColor;
        float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
        float noise(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f); return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y); }
        void main() {
            vec2 p = vWorld.xz; float away = distance(vWorld, uEye);
            // Ripples that the wind leaves
            float bend = noise(p * 0.7) * 5.0, wave = cos(p.x * 9.0 + p.y * 4.0 + bend) * exp(-away / 22.0);
            vec3 ground = normalize(cross(dFdy(vWorld), dFdx(vWorld)));
            if (ground.y < 0.0) ground = -ground;
            vec3 n = normalize(ground + vec3(0.9, 0.0, 0.4) * wave * 0.13 * noise(p * 0.35));
            float lit = shadow(vWorld, vec3(0.0, 1.0, 0.0)), sun = max(dot(n, uSun), 0.0) * lit;
            vec3 albedo = mix(vec3(0.50, 0.37, 0.22), vec3(0.64, 0.50, 0.32), noise(p * 0.25) * 0.7 + noise(p * 1.7) * 0.3);
            albedo *= 0.92 + 0.16 * mix(0.5, hash(floor(p * 90.0)), exp(-away / 9.0));
            vec3 color = albedo * (vec3(0.42, 0.50, 0.60) + vec3(1.62, 1.44, 1.18) * sun);
            vec3 eye = normalize(uEye - vWorld);
            color = mix(color, sky(vec3(-eye.x, 0.02, -eye.z)), 1.0 - exp(-away * away / 60000.0));
            oColor = vec4(finish(color), 1.0);
        }
        """;

    public const string WaterFragment = "in vec3 vWorld; in vec2 vSlope;\n" + Common + """

        uniform vec4 uClipA; uniform sampler2D uCut; uniform vec4 uCutRange; uniform mat4 uToShip; uniform float uTime; uniform float uChop;
        out vec4 oColor;
        float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
        float noise(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f); return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y); }
        void main() {
            // No water inside the hull. The width of the room inside comes from the ship's own table.
            vec3 s = (uToShip * vec4(vWorld, 1.0)).xyz;
            if (dot(uClipA, vec4(s, 1.0)) < 0.0) discard;
            vec2 at = vec2((s.z - uCutRange.x) / (uCutRange.y - uCutRange.x), (s.y - uCutRange.z) / (uCutRange.w - uCutRange.z));
            float outside = 9.0;
            if (at.x > 0.0 && at.x < 1.0 && at.y < 1.0) {
                vec2 cells = vec2(textureSize(uCut, 0));
                float room = texture(uCut, (clamp(at, 0.0, 1.0) * (cells - 1.0) + 0.5) / cells).r;
                outside = abs(s.x) - room;
                if (outside < 0.0) discard;
                if (room <= 0.0) outside = 9.0;
            }
            float away = distance(vWorld, uEye), fine = exp(-away / 45.0);
            vec2 p = vWorld.xz, slope = vSlope;
            slope += uChop * fine * 0.10 * vec2(cos(p.x * 2.3 + p.y * 1.1 + uTime * 1.7) + cos(p.x * 5.1 - p.y * 3.2 - uTime * 2.4) * 0.7, cos(p.y * 2.7 - p.x * 1.3 + uTime * 1.5) + cos(p.y * 4.6 + p.x * 3.9 + uTime * 2.9) * 0.7);
            slope += uChop * exp(-away / 14.0) * 0.22 * (vec2(noise(p * 6.3 + uTime * 1.1), noise(p * 6.3 + 17.0 - uTime * 0.9)) - 0.5);
            slope += uChop * exp(-away / 90.0) * 0.16 * (vec2(noise(p * 1.9 + uTime * 0.6), noise(p * 1.9 + 40.0 - uTime * 0.5)) - 0.5);
            vec3 n = normalize(vec3(-slope.x, 1.0, -slope.y)), eye = normalize(uEye - vWorld);
            if (uEye.y < vWorld.y) n = -n;
            float mirror = 0.03 + 0.97 * pow(1.0 - max(dot(n, eye), 0.0), 5.0), lit = shadow(vWorld, vec3(0.0, 1.0, 0.0));
            vec3 up = reflect(-eye, n); up.y = abs(up.y);
            vec3 deep = mix(vec3(0.010, 0.075, 0.095), vec3(0.03, 0.20, 0.21), clamp(vWorld.y * 0.9 + 0.35, 0.0, 1.0)) * (0.65 + 0.35 * lit);
            vec3 color = mix(deep, sky(normalize(up)) * (0.72 + 0.28 * lit), mirror);
            color += vec3(1.0, 0.86, 0.62) * pow(max(dot(normalize(up), uSun), 0.0), 260.0) * 1.6 * lit * step(0.0, uSun.y);
            // Foam where the hull parts the water
            float edge = smoothstep(0.30, 0.04, outside + 0.30 * (noise(p * 3.1 + uTime * 0.35) - 0.35) - 0.05);
            float bubbles = smoothstep(0.35, 0.75, noise(p * 7.0 - uTime * 0.5) * 0.6 + noise(p * 17.0 + uTime * 0.6) * 0.4 + edge * 0.35);
            float foam = edge * bubbles;
            color = mix(color, vec3(0.86, 0.91, 0.90) * (0.6 + 0.4 * lit), foam * 0.6);
            color = mix(color, sky(vec3(-eye.x, 0.02, -eye.z)), 1.0 - exp(-away * away / 160000.0));
            oColor = vec4(finish(color), mix(0.80, 1.0, clamp(mirror * 1.6 + foam + away / 60.0, 0.0, 1.0)));
        }
        """;
}
