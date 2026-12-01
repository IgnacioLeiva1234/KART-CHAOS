using Photon.Pun;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class MolotovProjectile : NetworkHazard
{
    [SerializeField] private GameObject flameStreamPrefab;
    [SerializeField] private float fireDuration = 6f;
    [SerializeField] private float burnDuration = 3f;
    [SerializeField] private float damageInterval = 1f;
    private Vector3 origin, velocity, gravity, previousPosition;
    private float flightTime, radius = .18f, fireRadius = 2.5f;
    private bool exploded;
    public bool HasExploded => exploded;
    public Vector3 ImpactPoint { get; private set; }

    protected override void Awake()
    {
        base.Awake();
        var body = GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
    }
    protected override void OnSpawnData(object[] payload)
    {
        origin = previousPosition = transform.position;
        velocity = (Vector3)payload[0];
        gravity = (Vector3)payload[1];
        flightTime = (float)payload[2];
        radius = (float)payload[3];
        fireRadius = (float)payload[4];
    }
    private void FixedUpdate()
    {
        if (!IsInitialized || exploded) return;
        Vector3 position = MolotovTrajectory.Position(origin, velocity, gravity, Age);
        if (HasAuthority && MolotovTrajectory.FirstHit(previousPosition, position, radius, Owner, transform, out var hit))
        {
            var target = DestructibleTarget.Find(hit.collider.transform);
            Vector3 groundPoint = hit.point;
            Vector3 groundNormal = hit.normal;
            bool hasGround = target == null || FindGroundBelow(hit.point, out groundPoint, out groundNormal);
            if (IsNetworked)
            {
                var targetView = target != null ? target.GetComponentInParent<PhotonView>() : null;
                int targetId = targetView != null ? targetView.ViewID : 0;
                NetworkView.RPC(nameof(Explode), RpcTarget.AllBuffered, hit.point, targetId,
                    hasGround, groundPoint, groundNormal, Now);
            }
            else ApplyImpact(hit.point, target, hasGround, groundPoint, groundNormal, Now);
            return;
        }
        transform.position = previousPosition = position;
        Vector3 tangent = velocity + gravity * Age;
        if (tangent.sqrMagnitude > .01f) transform.rotation = Quaternion.LookRotation(tangent);
        if (HasAuthority && Age > flightTime + 5f) { exploded = true; Despawn(); }
    }
    private bool FindGroundBelow(Vector3 point, out Vector3 groundPoint, out Vector3 groundNormal)
    {
        groundPoint = point;
        groundNormal = Vector3.up;
        float closest = float.MaxValue;
        foreach (var hit in Physics.RaycastAll(point + Vector3.up * .2f, Vector3.down, 12f,
                     ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.normal.y <= .1f || hit.distance >= closest ||
                DestructibleTarget.Find(hit.collider.transform) != null ||
                hit.collider.GetComponentInParent<NetworkHazard>() != null) continue;
            closest = hit.distance;
            groundPoint = hit.point;
            groundNormal = hit.normal;
        }
        return closest < float.MaxValue;
    }

    [PunRPC]
    private void Explode(Vector3 point, int targetId, bool hasGround, Vector3 groundPoint,
        Vector3 groundNormal, double when, PhotonMessageInfo info)
    {
        if (!ValidSender(info) || exploded) return;
        var targetView = targetId != 0 ? PhotonView.Find(targetId) : null;
        var target = targetView != null ? DestructibleTarget.Find(targetView.transform) : null;
        ApplyImpact(point, target, hasGround, groundPoint, groundNormal, when);
    }

    private void ApplyImpact(Vector3 point, DestructibleTarget target, bool hasGround,
        Vector3 groundPoint, Vector3 groundNormal, double when)
    {
        exploded = true;
        ImpactPoint = point;
        foreach (var renderer in GetComponentsInChildren<Renderer>()) renderer.enabled = false;
        foreach (var col in GetComponentsInChildren<Collider>()) col.enabled = false;
        float age = Mathf.Max(0f, (float)(Now - when));
        // El receptor puede haber salido del lugar donde la botella golpeó su carrocería.
        if (target != null && age < burnDuration)
            PowerUpDamage.Ignite(target, Owner, flameStreamPrefab, burnDuration, damageInterval, 1, age);

        float remaining = hasGround ? Mathf.Max(0f, fireDuration - age) : 0f;
        if (remaining > 0f)
        {
            var area = new GameObject("MolotovFireArea").AddComponent<MolotovFireArea>();
            area.Initialize(groundPoint, groundNormal, Owner, flameStreamPrefab, fireRadius, remaining, burnDuration, damageInterval);
        }
        Despawn(remaining + .2f);
    }
}
