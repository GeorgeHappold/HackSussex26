using UnityEngine;

// Add new types at the END so existing prefabs keep their type
public enum ItemType { Shield, Jump, SpeedBoost, Heart, SeaMine }

// Makes a pickup item float on the SimpleWater surface: rides the waves, bobs gently and spins.
// When the player gets close it is collected: Heart adds a heart, SeaMine removes one,
// the others start a timed power-up.
public class FloatingItem : MonoBehaviour
{
    [Header("Item")]
    public ItemType type;

    [Header("Floating")]
    public SimpleWater water;              // found automatically if left empty
    public float waterHeight = 0f;         // used only if there is no SimpleWater
    public float floatHeight = 0.5f;       // how high above the wave the item sits
    public float bobAmount = 0.15f;        // extra up/down bob on top of the waves
    public float bobSpeed = 2f;

    [Header("Spinning")]
    public float spinSpeed = 60f;          // degrees per second around the vertical axis

    [Header("Pickup")]
    public float pickupPadding = 0.5f;     // extra reach around the item's visible shape
    public float pickupRadius = 1.5f;      // also counts as touching within this distance of the centre (sideways)
    public float pickupHeight = 3f;        // ...and this far above/below

    [Header("Sound")]
    public AudioClip pickupSound;          // played when the item is collected (for the SeaMine: its explosion)
    [Range(0f, 1f)] public float pickupVolume = 1f;

    float bobPhase;
    PlayerHealth player;
    Renderer[] itemRenderers;
    Collider[] playerColliders;

    void Start()
    {
        if (water == null) water = FindFirstObjectByType<SimpleWater>();
        player = PlayerHealth.FindOrCreate();
        if (player != null) playerColliders = player.GetComponentsInChildren<Collider>();
        itemRenderers = GetComponentsInChildren<Renderer>();
        bobPhase = Random.Range(0f, Mathf.PI * 2f);   // so items don't all bob in sync
    }

    void Update()
    {
        Vector3 pos = transform.position;
        float surface = water != null ? water.GetHeight(pos) : waterHeight;
        pos.y = surface + floatHeight + Mathf.Sin(Time.time * bobSpeed + bobPhase) * bobAmount;
        transform.position = pos;

        transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);

        if (player != null && IsTouchingPlayer())
            TryPickUp();
    }

    // Touching = the item's visible shape (plus padding) overlaps the player's body,
    // OR the player is close to the item's centre. Works for big models and items floating high.
    bool IsTouchingPlayer()
    {
        Vector3 d = player.transform.position - transform.position;
        float sideways = new Vector2(d.x, d.z).magnitude;
        if (sideways <= pickupRadius && Mathf.Abs(d.y) <= pickupHeight) return true;

        if (!TryGetBounds(itemRenderers, out Bounds itemBounds)) return false;
        itemBounds.Expand(pickupPadding * 2f);
        return itemBounds.Intersects(PlayerBounds());
    }

    Bounds PlayerBounds()
    {
        bool found = false;
        Bounds b = new Bounds(player.transform.position, Vector3.one * 0.5f);
        if (playerColliders != null)
        {
            foreach (Collider c in playerColliders)
            {
                if (c == null || !c.enabled) continue;
                if (!found) { b = c.bounds; found = true; }
                else b.Encapsulate(c.bounds);
            }
        }
        return b;
    }

    static bool TryGetBounds(Renderer[] renderers, out Bounds b)
    {
        b = default;
        bool found = false;
        if (renderers == null) return false;
        foreach (Renderer r in renderers)
        {
            if (r == null) continue;
            if (!found) { b = r.bounds; found = true; }
            else b.Encapsulate(r.bounds);
        }
        return found;
    }

    void TryPickUp()
    {
        switch (type)
        {
            case ItemType.Heart:
                // Only used up if it actually adds a heart (stays on the water when health is full)
                if (player.Heal(1))
                {
                    PlayPickupSound();
                    Destroy(gameObject);
                }
                break;

            case ItemType.SeaMine:
                // Hurts exactly like a shark bite (a Shield blocks it too). Explodes on contact,
                // unless the player is still in the safe window after a hit; then it stays armed.
                if (player.IsInvulnerable || player.IsDead) break;
                if (player.TakeDamage(1)) Debug.Log("Hit a sea mine!");
                if (!player.IsDead) PlayPickupSound();   // explosion (skipped if this killed the player: death sound plays alone)
                Destroy(gameObject);
                break;

            default:
                // Shield / Jump / SpeedBoost: timed power-ups (see PlayerPowerUps)
                if (player.PowerUps != null) player.PowerUps.Activate(type);
                PlayPickupSound();
                Destroy(gameObject);
                break;
        }
    }

    // Plays the pickup sound as 2D audio (same loudness wherever the camera is),
    // on a temporary object so it keeps playing after this item is destroyed.
    void PlayPickupSound()
    {
        if (pickupSound == null) return;
        GameObject go = new GameObject("PickupSound");
        AudioSource src = go.AddComponent<AudioSource>();
        src.clip = pickupSound;
        src.volume = pickupVolume;
        src.spatialBlend = 0f;
        src.Play();
        Destroy(go, pickupSound.length + 0.1f);
    }

    void OnDrawGizmosSelected()
    {
        // Green box = the area the player has to enter to touch this item
        Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.6f);
        Gizmos.DrawWireCube(transform.position, new Vector3(pickupRadius * 2f, pickupHeight * 2f, pickupRadius * 2f));
    }
}
