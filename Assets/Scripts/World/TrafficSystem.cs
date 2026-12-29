using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>Looping ambient traffic. With no lanes assigned it drives a two-lane loop along the street.</summary>
public sealed class TrafficSystem : MonoBehaviour
{
    [Serializable]
    public sealed class Lane
    {
        [Tooltip("At least two points. The lane loops back to the first.")]
        public Transform[] Waypoints = new Transform[0];
        public int CarCount = 4;
        public float Speed = 8f;
    }

    [SerializeField] private Lane[] lanes = new Lane[0];
    [SerializeField] private int defaultCarCount = 6;
    [SerializeField] private float defaultSpeed = 8f;

    public event Action<Transform> HornHonked;

    private readonly List<TrafficCar> cars = new List<TrafficCar>();
    private bool night;

    private void Start()
    {
        foreach (Lane lane in lanes)
        {
            Vector3[] points = new Vector3[lane.Waypoints.Length];
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = lane.Waypoints[i].position;
            }

            Populate(points, lane.CarCount, lane.Speed);
        }

        if (lanes.Length == 0)
        {
            // Inner lanes only, so the outer lanes stay free for parked cars.
            Vector3[] loop =
            {
                new Vector3(1.9f, 0f, -62f), new Vector3(1.9f, 0f, 62f),
                new Vector3(-1.9f, 0f, 62f), new Vector3(-1.9f, 0f, -62f)
            };
            Populate(loop, defaultCarCount, defaultSpeed);
        }

        night = BellwoodClock.IsNight;
        ApplyHeadlights();
    }

    private void Update()
    {
        if (night != BellwoodClock.IsNight)
        {
            night = BellwoodClock.IsNight;
            ApplyHeadlights();
        }
    }

    internal void RaiseHorn(Transform car)
    {
        HornHonked?.Invoke(car);
    }

    private void ApplyHeadlights()
    {
        foreach (TrafficCar car in cars)
        {
            car.SetHeadlights(night);
        }
    }

    private void Populate(Vector3[] points, int count, float speed)
    {
        if (points.Length < 2 || count <= 0)
        {
            return;
        }

        float length = 0f;
        for (int i = 0; i < points.Length; i++)
        {
            length += Vector3.Distance(points[i], points[(i + 1) % points.Length]);
        }

        for (int i = 0; i < count; i++)
        {
            float travel = (i + 0.5f) * length / count;
            int segment = 0;
            while (travel > Vector3.Distance(points[segment], points[(segment + 1) % points.Length]))
            {
                travel -= Vector3.Distance(points[segment], points[(segment + 1) % points.Length]);
                segment = (segment + 1) % points.Length;
            }

            int next = (segment + 1) % points.Length;
            Vector3 position = Vector3.MoveTowards(points[segment], points[next], travel);
            Quaternion rotation = Quaternion.LookRotation(points[next] - points[segment]);

            GameObject go = new GameObject("TrafficCar");
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(position, rotation);
            TrafficCar car = go.AddComponent<TrafficCar>();
            car.Initialise(this, points, next, speed * Random.Range(0.85f, 1.15f));
            cars.Add(car);
        }
    }
}

/// <summary>One kinematic car following its lane and braking for obstacles.</summary>
public sealed class TrafficCar : MonoBehaviour
{
    private readonly RaycastHit[] hits = new RaycastHit[16];

    private TrafficSystem system;
    private Vector3[] points;
    private Vector3 position;
    private Rigidbody body;
    private AudioSource audioSource;
    private CarRig rig;
    private int next;
    private float cruise;
    private float speed;
    private float blockedFor;
    private float ignoreCarsUntil;
    private float nextHorn;
    private float nextIdleHorn;

    public void Initialise(TrafficSystem owner, Vector3[] lanePoints, int nextPoint, float cruiseSpeed)
    {
        system = owner;
        points = lanePoints;
        next = nextPoint;
        cruise = cruiseSpeed;
        speed = cruiseSpeed;
        position = transform.position;

        rig = ProceduralCar.Build(transform, Color.HSVToRGB(Random.value, 0.6f, 0.6f), Color.white);

        body = gameObject.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.interpolation = RigidbodyInterpolation.Interpolate;

        BoxCollider box = gameObject.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.85f, 0f);
        box.size = new Vector3(2.1f, 1f, 4.4f);

        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 1f;
        nextIdleHorn = Time.time + Random.Range(15f, 60f);
    }

    public void SetHeadlights(bool on)
    {
        foreach (Light lamp in rig.Headlights)
        {
            lamp.enabled = on;
        }
    }

    private void FixedUpdate()
    {
        float delta = Time.fixedDeltaTime;
        Vector3 heading = (points[next] - position).normalized;
        float reach = 4f + speed * 0.8f;
        bool blocked = FindObstacle(heading, reach, out float gap, out bool byTraffic);
        float wanted = blocked ? cruise * Mathf.InverseLerp(1f, reach, gap) : cruise;
        speed = Mathf.MoveTowards(speed, wanted, (wanted < speed ? 20f : 4f) * delta);

        blockedFor = blocked && speed < 0.5f ? blockedFor + delta : 0f;
        if (byTraffic && blockedFor > 8f)
        {
            ignoreCarsUntil = Time.time + 2f;   // Breaks a mutual wait.
        }

        bool angry = blockedFor > 1.5f && !byTraffic && Time.time >= nextHorn;
        if (angry || Time.time >= nextIdleHorn)
        {
            nextHorn = Time.time + Random.Range(3f, 7f);
            nextIdleHorn = Time.time + Random.Range(20f, 60f);
            audioSource.PlayOneShot(ProceduralCar.HornClip, 0.6f);
            system.RaiseHorn(transform);
        }

        float step = speed * delta;
        Vector3 toNext = points[next] - position;
        if (toNext.magnitude <= step)
        {
            position = points[next];
            next = (next + 1) % points.Length;
        }
        else
        {
            position += toNext.normalized * step;
        }

        body.MovePosition(position);
        body.MoveRotation(Quaternion.Slerp(body.rotation, Quaternion.LookRotation(points[next] - position),
            1f - Mathf.Exp(-8f * delta)));

        foreach (Transform wheel in rig.Wheels)
        {
            wheel.Rotate(speed / 0.42f * Mathf.Rad2Deg * delta, 0f, 0f, Space.Self);
        }
    }

    private bool FindObstacle(Vector3 heading, float reach, out float gap, out bool byTraffic)
    {
        gap = reach;
        byTraffic = false;
        bool blocked = false;
        int count = Physics.SphereCastNonAlloc(position + Vector3.up * 0.9f + heading, 0.9f, heading, hits,
            reach, ~0, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            Collider other = hits[i].collider;
            if (other.transform.IsChildOf(transform))
            {
                continue;
            }

            // Zero distance means it already overlapped the cast, so only count what is ahead.
            if (hits[i].distance <= 0f && Vector3.Dot(other.bounds.center - position, heading) <= 1f)
            {
                continue;
            }

            bool isCar = other.GetComponentInParent<TrafficCar>() != null;
            bool matters = isCar
                ? Time.time >= ignoreCarsUntil
                : other.GetComponentInParent<ArcadeVehicleController>() != null ||
                  other.GetComponentInParent<ActionPlayerController>() != null ||
                  other.GetComponentInParent<IDamageable>() != null;

            if (matters && hits[i].distance < gap)
            {
                gap = hits[i].distance;
                byTraffic = isCar;
                blocked = true;
            }
        }

        return blocked;
    }
}
