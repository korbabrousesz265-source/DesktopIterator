using UnityEngine;

// DataPearl rendering and motion shared by loose pearls and the SS room collection.
public sealed class IteratorPearl : MonoBehaviour
{
    public Vector2 Position { get; private set; }
    public bool Held { get; private set; }
    public int Number { get; private set; }

    private Vector2 previousPosition;
    private Vector2 velocity;
    private SpriteRenderer body;
    private SpriteRenderer star;
    private SpriteRenderer glow;
    private Color bodyColor;
    private Color starColor;
    private float pixel;
    private float glimmerProgress = 1f;
    private float glimmerSpeed;
    private float glimmer;
    private float lastGlimmer;
    private int glimmerWait;

    internal void Initialize(Vector2 position, float gamePixel, Color color, int number,
        Sprite bodySprite, Sprite starSprite, Sprite glyphSprite, Sprite glimmerSprite)
    {
        Position = previousPosition = position;
        pixel = gamePixel;
        Number = number;
        bodyColor = color;
        starColor = Color.Lerp(new Color(color.r * 1.3f, color.g * 1.3f, color.b * 1.3f), Color.white, 0.5f);
        body = CreateLayer("Pearl", bodySprite, 6);
        star = CreateLayer("Highlight", starSprite, 7);
        star.transform.localPosition = new Vector2(-0.5f, 1.5f) * pixel;
        if (glyphSprite != null)
            CreateLayer("Glyph", glyphSprite, -21).color = Color.black;
        if (glimmerSprite != null)
            glow = CreateLayer("Glimmer", glimmerSprite, -22);
        Render(1f);
    }

    internal void PickUp()
    {
        Held = true;
        velocity = Vector2.zero;
    }

    internal void HoldAt(Vector2 position)
    {
        velocity = Vector2.ClampMagnitude(position - Position, 8f * pixel);
        Position = previousPosition = position;
    }

    internal void Release() => Held = false;

    internal void OrbitStep(Vector2 target)
    {
        previousPosition = Position;
        Position = Vector2.Lerp(Position, target, 0.05f);
        velocity = Vector2.zero;
    }

    internal void Step(Vector2? hoverTarget, Vector2 min, Vector2 max, bool inspecting = false)
    {
        if (!Held)
        {
            previousPosition = Position;
            Vector2 proposed = Position + velocity;
            Position = new Vector2(Mathf.Clamp(proposed.x, min.x, max.x),
                Mathf.Clamp(proposed.y, min.y, max.y));
            if (proposed.x != Position.x)
                velocity.x *= -0.4f;
            if (proposed.y != Position.y)
                velocity.y *= -0.4f;
            velocity *= 0.999f;
            if (inspecting && hoverTarget.HasValue)
            {
                Vector2 delta = hoverTarget.Value - Position;
                float distance = delta.magnitude / pixel;
                float acceleration = Mathf.Clamp(2f - distance / 100f, 0.5f, 2f);
                velocity += Vector2.ClampMagnitude(delta, 40f * pixel) * (acceleration / 40f);
                if (velocity.magnitude > 8f * pixel) velocity *= 0.5f;
                if (distance < 40f) velocity = velocity * 0.52f + delta * 0.09f;
            }
            else if (hoverTarget.HasValue)
            {
                float damping = Mathf.Lerp(0.999f, 0.9f,
                    Mathf.InverseLerp(1f, 6f, velocity.magnitude / pixel));
                velocity = velocity * damping +
                    Vector2.ClampMagnitude(hoverTarget.Value - Position, 100f * pixel) * 0.004f;
            }
        }

        // SS room pearls keep the static highlight. Loose DataPearls can glimmer.
        if (Number != 0)
            return;
        lastGlimmer = glimmer;
        glimmer = Mathf.Sin(glimmerProgress * Mathf.PI) * Random.value;
        if (glimmerProgress < 1f)
            glimmerProgress = Mathf.Min(1f, glimmerProgress + glimmerSpeed);
        else if (glimmerWait > 0)
            glimmerWait--;
        else
        {
            glimmerWait = Random.Range(20, 40);
            glimmerProgress = 0f;
            glimmerSpeed = 1f / Random.Range(5f, 15f);
        }
    }

    internal void Render(float fraction)
    {
        transform.position = Vector2.Lerp(previousPosition, Position, fraction);
        float shine = Mathf.Lerp(lastGlimmer, glimmer, fraction);
        body.color = Color.Lerp(bodyColor, Color.white, shine);
        star.color = Color.Lerp(starColor, Color.white, shine);
        if (glow != null)
        {
            glow.enabled = shine > 0f;
            glow.color = new Color(1f, 1f, 1f, shine * 0.5f);
            glow.transform.localScale = Vector3.one * (20f * shine * pixel);
        }
    }

    private SpriteRenderer CreateLayer(string layerName, Sprite sprite, int order)
    {
        GameObject layer = new GameObject(layerName);
        layer.transform.SetParent(transform, false);
        layer.transform.localScale = Vector3.one * pixel;
        SpriteRenderer renderer = layer.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingOrder = order;
        return renderer;
    }
}
