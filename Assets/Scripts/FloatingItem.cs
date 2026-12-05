using UnityEngine;

public enum ItemType { Shield, Jump, SpeedBoost, Heart }

// Makes a pickup item float on the SimpleWater surface: rides the waves, bobs gently and spins.
// The item's effect will be added later; `type` says which item this is.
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

    float bobPhase;

    void Start()
    {
        if (water == null) water = FindFirstObjectByType<SimpleWater>();
        bobPhase = Random.Range(0f, Mathf.PI * 2f);   // so items don't all bob in sync
    }

    void Update()
    {
        Vector3 pos = transform.position;
        float surface = water != null ? water.GetHeight(pos) : waterHeight;
        pos.y = surface + floatHeight + Mathf.Sin(Time.time * bobSpeed + bobPhase) * bobAmount;
        transform.position = pos;

        transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
    }
}
