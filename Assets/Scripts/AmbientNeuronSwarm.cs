using UnityEngine;

// Five Pebbles' room swarmer orbit, driven by the Saint-line meditation values.
internal sealed class AmbientNeuronSwarm : System.IDisposable
{
    // Saint's Moon has seven SLOracleSwarmers; see SLOrcacleState.ForceResetState.
    internal const int Count = 7;

    private sealed class Neuron
    {
        internal readonly GameObject Root;
        private readonly SpriteRenderer halo;
        private readonly SpriteRenderer body;
        private readonly SpriteRenderer[] fins = new SpriteRenderer[2];
        private readonly SpriteRenderer cap;
        private readonly float pixel;
        private float rotation;
        private float revolveSpeed;

        internal Neuron(Transform parent, SSRoomPearls room, float pixel, int index)
        {
            this.pixel = pixel;
            Root = new GameObject($"Swarmer {index + 1}");
            Root.transform.SetParent(parent, false);

            GameObject glow = new GameObject("Flat light");
            glow.transform.SetParent(Root.transform, false);
            halo = glow.AddComponent<SpriteRenderer>();
            halo.sprite = room.LightSpot;
            halo.sortingOrder = -23;
            halo.color = new Color(1f, 1f, 1f, 0.2f);
            // The source Futile_White is 16 game pixels across at scale 1.5.
            // LightSpot has a 32-PPU one-unit footprint, so scale it to 24 game pixels.
            halo.transform.localScale = Vector3.one * (24f * pixel);

            GameObject core = new GameObject("Swarmer body");
            core.transform.SetParent(Root.transform, false);
            body = core.AddComponent<SpriteRenderer>();
            body.sprite = room.BodySprite;
            body.sortingOrder = 6;
            body.color = Color.white;
            body.transform.localScale = new Vector3(0.75f, 1.2f, 1f) * pixel;

            for (int i = 0; i < fins.Length; i++)
            {
                var fin = new GameObject(i == 0 ? "Swarmer eye upper" : "Swarmer eye lower");
                fin.transform.SetParent(Root.transform, false);
                fins[i] = fin.AddComponent<SpriteRenderer>();
                fins[i].sprite = room.SwarmerFinSprite;
                fins[i].sortingOrder = 6;
                fins[i].color = Color.white;
            }

            var capObject = new GameObject("Swarmer eye cap");
            capObject.transform.SetParent(Root.transform, false);
            cap = capObject.AddComponent<SpriteRenderer>();
            cap.sprite = room.SwarmerCapSprite;
            cap.sortingOrder = 7;
            cap.color = Color.gray;
        }

        internal void Set(Vector2 position, bool pinging)
        {
            Root.transform.position = position;
            halo.color = new Color(1f, 1f, 1f, 0.2f);

            // OracleSwarmer's original sprites collapse to the JetFishEyeA body
            // during meditation and unfold only while its ping is active.
            if (!pinging)
            {
                rotation = 0f;
                revolveSpeed = 0f;
            }
            else
            {
                revolveSpeed += Random.Range(-1f, 1f) / 120f;
                revolveSpeed = Mathf.Clamp(revolveSpeed, -0.025f, 0.025f) * 0.99f;
                rotation += revolveSpeed;
            }

            const float tau = Mathf.PI * 2f;
            Vector2 direction = Vector2.up;
            float sine = Mathf.Sin(rotation * tau);
            float cosine = Mathf.Cos(rotation * tau);
            float directionAngle = 90f;
            body.transform.rotation = Quaternion.Euler(0f, 0f, directionAngle);
            for (int i = 0; i < fins.Length; i++)
            {
                fins[i].transform.position = position - direction * (4f * pixel);
                float sign = i == 0 ? -1f : 1f;
                fins[i].transform.rotation = Quaternion.Euler(0f, 0f,
                    directionAngle + 90f + sign * 10f * sine);
                fins[i].transform.localScale = new Vector3(pixel, sign * sine * pixel, 1f);
            }
            Vector2 perpendicular = new Vector2(-direction.y, direction.x);
            cap.transform.position = position + perpendicular * (2f * cosine * Mathf.Sign(sine) * pixel);
            cap.transform.rotation = Quaternion.Euler(0f, 0f, directionAngle);
            cap.transform.localScale = new Vector3((1f - Mathf.Abs(cosine)) * pixel, pixel, 1f);
        }
    }

    private readonly SSOraclePetBrain brain;
    private readonly Neuron[] neurons = new Neuron[Count];
    private readonly Vector2[] positions = new Vector2[Count];
    private int tick;

    internal AmbientNeuronSwarm(Transform parent, SSRoomPearls room, SSOraclePetBrain brain)
    {
        this.brain = brain;
        for (int i = 0; i < neurons.Length; i++)
        {
            neurons[i] = new Neuron(parent, room, brain.GamePixel, i);
            neurons[i].Root.SetActive(false);
        }
    }

    internal Vector2 Position(int index) => positions[index];

    internal void Begin(Vector2 center)
    {
        tick = 0;
        for (int i = 0; i < neurons.Length; i++)
        {
            float angle = i * (Mathf.PI * 2f / neurons.Length);
            positions[i] = center + new Vector2(Mathf.Cos(angle), -Mathf.Sin(angle)) * (90f * brain.GamePixel);
            neurons[i].Root.SetActive(true);
            neurons[i].Set(positions[i], false);
        }
    }

    internal void Step(Vector2 center, bool active, PearlDischarge discharge)
    {
        if (active)
        {
            tick++;
            float phase = tick * 0.035f;
            for (int i = 0; i < neurons.Length; i++)
            {
                float breathing = i % 2 != 0 ? 20f * Mathf.Cos(phase) : 20f * Mathf.Sin(phase);
                float angle = i * (Mathf.PI * 2f / neurons.Length) + tick * 0.0035f;
                float radius = (90f + breathing) * brain.GamePixel;
                Vector2 target = center + new Vector2(Mathf.Cos(angle), -Mathf.Sin(angle)) * radius;
                positions[i] = Vector2.Lerp(positions[i], target, 0.05f);
            }
        }
        for (int i = 0; i < neurons.Length; i++)
            neurons[i].Set(positions[i], discharge != null && discharge.IsPinging(i));
    }

    internal void Hide()
    {
        foreach (Neuron neuron in neurons)
            neuron.Root.SetActive(false);
    }

    public void Dispose()
    {
        foreach (Neuron neuron in neurons)
            Object.Destroy(neuron.Root);
    }
}
