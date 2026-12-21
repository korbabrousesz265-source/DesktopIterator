using System.Collections.Generic;
using UnityEngine;

// Saint-line ElectricDeath.SparkFlash, anchored to the room pearls for the desktop behavior.
internal sealed class PearlDischarge : System.IDisposable
{
    private readonly GameObject root = new GameObject("Pearl discharge");
    private readonly SSOraclePetBrain brain;
    private readonly SSRoomPearls room;
    private readonly float pixel;
    private readonly Material[] lightMaterials = new Material[3];
    private readonly Material sparkMaterial;
    private readonly List<Flash> flashes = new List<Flash>();
    private readonly int[] ping = new int[AmbientNeuronSwarm.Count];
    private int tick, count;
    private bool preview;
    private string subject;

    internal PearlDischarge(SSRoomPearls room)
    {
        this.room = room;
        brain = room.GetComponent<SSOraclePetBrain>();
        pixel = brain.GamePixel;
        Shader lightShader = Resources.Load<Shader>("OracleElectricFlash") ??
            Shader.Find("DesktopIterator/OracleElectricFlash");
        for (int i = 0; i < lightMaterials.Length; i++)
        {
            lightMaterials[i] = new Material(lightShader != null ? lightShader : Shader.Find("Sprites/Default"));
            if (lightMaterials[i].HasProperty("_FlashType"))
                lightMaterials[i].SetFloat("_FlashType", i);
        }
        sparkMaterial = new Material(Shader.Find("Sprites/Default"));
    }

    internal void Begin(int number, bool diagnostic, string objectName)
    {
        preview = diagnostic;
        subject = objectName;
        tick = 0;
        count = Mathf.Clamp(number, 1, ping.Length);
        System.Array.Clear(ping, 0, ping.Length);
        root.SetActive(true);
        if (preview) Debug.Log($"{subject} orbit started count={count}");
    }

    internal bool IsPinging(int index) => index >= 0 && index < count && ping[index] > 0;

    internal Vector2 Target(int i, Vector2 center)
    {
        float phase = tick * 0.035f;
        float radius = pixel * (90f + 20f * (i % 2 == 0 ? Mathf.Sin(phase) : Mathf.Cos(phase)));
        float theta = i * (2f * Mathf.PI / count) + tick * 0.0035f;
        Vector2 margin = Vector2.one * (115f * pixel);
        center = Vector2.Max(brain.RoomToWorld(Vector2.zero) + margin,
            Vector2.Min(brain.RoomToWorld(brain.RoomSizePixels) - margin, center));
        return center + new Vector2(Mathf.Cos(theta), -Mathf.Sin(theta)) * radius;
    }

    internal void Step(Vector2[] positions, bool active)
    {
        tick++;
        foreach (Flash flash in flashes) flash.Step();
        if (!active || tick <= 120) return;
        for (int i = 0; i < count; i++)
        {
            if (ping[i] > 0)
            {
                ping[i]--;
                continue;
            }
            if (!(preview && tick == 121 && i == 0) && Random.value > 0.0015f) continue;
            ping[i] = 40;
            Flash flash = flashes.Find(item => item.Free);
            if (flash == null)
            {
                flash = new Flash(root.transform, room, pixel, lightMaterials, sparkMaterial);
                flashes.Add(flash);
            }
            flash.Start(positions[i]);
            if (preview) Debug.Log($"{subject} flash tick={tick}, index={i}");
        }
    }

    internal void Hide()
    {
        if (root == null) return;
        foreach (Flash flash in flashes) flash.Reset();
        root.SetActive(false);
    }

    public void Dispose()
    {
        foreach (Flash flash in flashes) flash.Dispose();
        flashes.Clear();
        Object.Destroy(root);
        foreach (Material material in lightMaterials)
            if (material != null) Object.Destroy(material);
        if (sparkMaterial != null) Object.Destroy(sparkMaterial);
    }

    private sealed class Flash : System.IDisposable
    {
        private const int SparkCapacity = 32;
        private readonly GameObject node = new GameObject("Spark flash");
        private readonly SpriteRenderer[] lights = new SpriteRenderer[3];
        private readonly SpriteRenderer burstLight;
        private readonly Spark[] sparks = new Spark[SparkCapacity];
        private readonly Vector3[] vertices = new Vector3[SparkCapacity * 3];
        private readonly Color[] colors = new Color[SparkCapacity * 3];
        private readonly int[] triangles = new int[SparkCapacity * 3];
        private readonly Mesh mesh = new Mesh { name = "Oracle green spark triangles" };
        private readonly MeshRenderer sparkRenderer;
        private readonly float pixel;
        private float size;
        private float lifeTime;
        private float life;
        private float lastLife;
        private float burstRadius;
        private float burstLife;
        private bool flashing;
        internal bool Free => !node.activeSelf;

        private struct Spark
        {
            internal Vector2 position, lastPosition, lastLastPosition, lastLastLastPosition;
            internal Vector2 velocity;
            internal float gravity, life;
            internal int lifeTime;
            internal bool active;
        }

        internal Flash(Transform parent, SSRoomPearls room, float scale,
            Material[] materials, Material sparkMaterial)
        {
            pixel = scale;
            node.transform.SetParent(parent, false);
            for (int i = 0; i < lights.Length; i++)
            {
                var layer = new GameObject(i == 2 ? "FlareBombBothSides" :
                    i == 0 ? "LightSourceBothSides" : "FlatLightBothSides").AddComponent<SpriteRenderer>();
                layer.transform.SetParent(node.transform, false);
                layer.sprite = room.LightSpot;
                layer.sharedMaterial = materials[i];
                layer.sortingOrder = i == 0 ? -23 : i + 8;
                layer.color = new Color(0f, 1f, 0f, 0f);
                lights[i] = layer;
            }

            var bloom = new GameObject("Local cyan environmental flash");
            bloom.transform.SetParent(node.transform, false);
            burstLight = bloom.AddComponent<SpriteRenderer>();
            burstLight.sprite = room.LightSpot;
            // Rain World's ExplosionLight lights the room map; it is not a visible
            // screen-sized sprite. Keep only a small desktop proxy at the discharge.
            burstLight.sharedMaterial = sparkMaterial;
            burstLight.sortingOrder = 7;
            burstLight.color = new Color(0f, 1f, 1f, 0f);
            burstLight.enabled = false;

            var particles = new GameObject("Spark triangles");
            particles.transform.SetParent(node.transform, false);
            particles.AddComponent<MeshFilter>().sharedMesh = mesh;
            sparkRenderer = particles.AddComponent<MeshRenderer>();
            sparkRenderer.sharedMaterial = sparkMaterial;
            sparkRenderer.sortingOrder = 9;
            mesh.MarkDynamic();
            for (int i = 0; i < SparkCapacity; i++)
            {
                triangles[i * 3] = i * 3;
                triangles[i * 3 + 1] = i * 3 + 1;
                triangles[i * 3 + 2] = i * 3 + 2;
                for (int j = 0; j < 3; j++) colors[i * 3 + j] = Color.green;
            }
            mesh.vertices = vertices;
            mesh.colors = colors;
            mesh.triangles = triangles;
            sparkRenderer.enabled = false;
            node.SetActive(false);
        }

        internal void Reset()
        {
            flashing = false;
            System.Array.Clear(sparks, 0, sparks.Length);
            foreach (SpriteRenderer layer in lights) layer.enabled = false;
            burstLight.enabled = false;
            sparkRenderer.enabled = false;
            burstLife = 0f;
            node.SetActive(false);
        }

        internal void Start(Vector2 origin)
        {
            node.transform.position = origin;
            node.SetActive(true);
            size = 0.75f + Random.value;
            lifeTime = Mathf.Lerp(2f, 16f, size * Random.value);
            life = lastLife = 1f;
            burstRadius = Random.Range(500f, 900f);
            burstLife = 1f;
            flashing = true;
            System.Array.Clear(sparks, 0, sparks.Length);
            foreach (SpriteRenderer layer in lights) layer.enabled = true;
            burstLight.enabled = true;
            sparkRenderer.enabled = false;
        }

        internal void Step()
        {
            if (Free) return;
            StepSparks();
            if (burstLife > 0f)
                burstLife = Mathf.Max(0f, burstLife - 0.1f);
            if (flashing)
            {
                SpawnSpark();
                if (life <= 0f && lastLife <= 0f)
                {
                    flashing = false;
                    foreach (SpriteRenderer layer in lights) layer.enabled = false;
                }
                else
                {
                    lastLife = life;
                    life = Mathf.Max(0f, life - 1f / lifeTime);
                    DrawLights();
                }
            }
            DrawBurstLight();
            DrawSparks();
            if (!flashing && System.Array.TrueForAll(sparks, spark => !spark.active))
                Reset();
        }

        private void DrawLights()
        {
            float sine = Mathf.Sin(life * Mathf.PI);
            float pulse = Mathf.Pow(Mathf.Max(0f, sine), 0.5f);
            float baseSize = Mathf.Lerp(20f, 120f, Mathf.Pow(size, 1.5f));
            float commonSize = pulse * Random.Range(0.8f, 1.2f) * baseSize * 0.5f * pixel;
            // LightSpot is already a 1-world-unit Sprite (32 PPU). The source's
            // Futile_White layers use a 16-pixel quad, so carrying that width as a
            // Unity transform multiplier expands the glow sixteenfold and washes
            // most of the transparent desktop green. commonSize already contains
            // the game-pixel-to-world conversion; use it directly here.
            lights[0].transform.localScale = Vector3.one * commonSize;
            lights[1].transform.localScale = Vector3.one * commonSize;
            float flareScale = Mathf.Lerp(0.5f, 1f, sine) * Random.Range(0.8f, 1.2f) *
                               baseSize / 8f * pixel * 16f;
            // FlareBombBothSides is a texture flare in the game, while LightSpot is a
            // broad radial gradient here. Keep its source size curve but cap the desktop
            // proxy to a local 64-game-pixel diameter so it cannot wash the window.
            lights[2].transform.localScale = Vector3.one * Mathf.Min(flareScale, 64f * pixel);
            lights[0].color = new Color(0f, 1f, 0f, pulse * Random.Range(0.6f, 1f));
            lights[1].color = new Color(0f, 1f, 0f, pulse * Random.Range(0.6f, 1f) * 0.2f);
            lights[2].color = new Color(0f, 1f, 0f, Mathf.Max(0f, sine) * Random.value);
        }

        private void DrawBurstLight()
        {
            if (burstLife <= 0f)
            {
                burstLight.enabled = false;
                return;
            }
            float strength = Mathf.Sqrt(burstLife);
            float radius = Mathf.Min(burstRadius * 0.05f, 40f) * pixel;
            burstLight.transform.localScale = Vector3.one * (radius * 2f);
            Color flicker = Color.Lerp(Color.cyan, Color.white, Random.value * strength);
            flicker.a = strength * 0.14f;
            burstLight.color = flicker;
        }

        private void SpawnSpark()
        {
            int index = System.Array.FindIndex(sparks, spark => !spark.active);
            if (index < 0) return;
            Vector2 direction = Random.insideUnitCircle.normalized;
            Vector2 velocity = direction * (60f * Random.value * pixel);
            int life = Random.Range(0, 4);
            if (Random.value < 0.1f) life = Random.Range(4, 50);
            sparks[index] = new Spark
            {
                position = direction * (30f * Random.value * pixel),
                velocity = velocity,
                gravity = Random.Range(0.4f, 0.9f) * pixel,
                life = 1f,
                lifeTime = life,
                active = life > 0
            };
            sparks[index].lastPosition = sparks[index].position;
            sparks[index].lastLastPosition = sparks[index].position;
            sparks[index].lastLastLastPosition = sparks[index].position;
        }

        private void StepSparks()
        {
            for (int i = 0; i < sparks.Length; i++)
            {
                Spark spark = sparks[i];
                if (!spark.active) continue;
                spark.lastLastLastPosition = spark.lastLastPosition;
                spark.lastLastPosition = spark.lastPosition;
                spark.lastPosition = spark.position;
                spark.velocity.y -= spark.gravity;
                spark.position += spark.velocity;
                spark.life -= 1f / spark.lifeTime;
                if (spark.life <= 0f) spark.active = false;
                sparks[i] = spark;
            }
        }

        private void DrawSparks()
        {
            bool any = false;
            for (int i = 0; i < sparks.Length; i++)
            {
                Spark spark = sparks[i];
                int first = i * 3;
                if (!spark.active)
                {
                    vertices[first] = vertices[first + 1] = vertices[first + 2] = Vector3.zero;
                    continue;
                }
                any = true;
                Vector2 tip = spark.position;
                Vector2 tail = spark.lastLastPosition;
                Vector2 direction = tail - tip;
                float minimum = 9f * pixel;
                if (direction.magnitude < minimum)
                {
                    direction = direction.sqrMagnitude > 0.000001f ? direction.normalized : -spark.velocity.normalized;
                    tail = tip + direction * minimum;
                }
                tail = Vector2.Lerp(tip, tail, Mathf.InverseLerp(0f, 0.1f, spark.life));
                Vector2 side = new Vector2(-(tip - tail).normalized.y, (tip - tail).normalized.x) * pixel;
                vertices[first] = tip + side;
                vertices[first + 1] = tip - side;
                vertices[first + 2] = tail;
            }
            sparkRenderer.enabled = any;
            if (!any) return;
            mesh.vertices = vertices;
            mesh.RecalculateBounds();
        }

        public void Dispose()
        {
            Object.Destroy(node);
            Object.Destroy(mesh);
        }
    }
}
