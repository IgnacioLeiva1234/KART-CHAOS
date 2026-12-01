using UnityEngine;

/// <summary>
/// Power-up Mina: coloca una mina terrestre en el piso, detrás del kart.
/// Reemplaza al viejo KartMineLayer.
///
/// SETUP (en la raíz del kart):
///  1. Add Component > "Mine Power Up".
///  2. Mine Prefab: el prefab de la mina (el que tiene LandMine).
/// </summary>
public class MinePowerUp : KartPowerUp
{
    [Header("Mina")]
    [SerializeField] private GameObject minePrefab;
    [Tooltip("Distancia detrás del kart si el modelo no tiene un MineDropPoint.")]
    [SerializeField] private float distanceBehind = 3f;
    [SerializeField] private float placeCooldown = 0.4f;

    [Header("Feedback (opcional)")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip placeSound;

    public override PowerUpType Type => PowerUpType.Mine;
    public override string DisplayName => "Mina";
    public override bool IsReady => minePrefab != null;

    public override bool Use(GameObject owner)
    {
        if (OnCooldown || owner == null || !PowerUpDamage.IsLocallyControlled(owner)) return false;

        if (minePrefab == null)
        {
            Debug.LogWarning("MinePowerUp: falta asignar el Mine Prefab en el Inspector.");
            return false;
        }

        if (!GetGroundBehind(owner.transform, out RaycastHit ground)) return false;
        GameObject mine = PowerUpNetwork.Spawn(minePrefab, ground.point,
            Quaternion.FromToRotation(Vector3.up, ground.normal), owner);
        if (mine == null) return false;

        StartCooldown(placeCooldown);

        if (audioSource != null && placeSound != null) audioSource.PlayOneShot(placeSound);
        return true;
    }

    // Punto detrás del kart, apoyado sobre el piso.
    private bool GetGroundBehind(Transform kart, out RaycastHit ground)
    {
        Transform dropPoint = kart.Find("MineDropPoint");
        Vector3 pos = dropPoint != null ? dropPoint.position :
            kart.position - Vector3.ProjectOnPlane(kart.forward, Vector3.up).normalized * distanceBehind;
        Vector3 origin = pos + Vector3.up * 3f;

        // Rayo hacia abajo; nos quedamos con el primer golpe que NO sea parte del kart.
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        ground = default;
        foreach (var h in hits)
        {
            if (h.transform.IsChildOf(kart) || DestructibleTarget.Find(h.transform) != null || h.normal.y < .4f) continue;
            if (h.distance < best)
            {
                best = h.distance;
                ground = h;
            }
        }
        return best < float.MaxValue;
    }
}
