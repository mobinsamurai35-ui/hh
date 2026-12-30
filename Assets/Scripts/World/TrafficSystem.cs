using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// Cars are a sign of life. Under the King nothing drives. Every district given back returns a couple of cars,
/// and only to streets that are alive; far from the player they move to a road nearby.
/// </summary>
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
    [SerializeField] private int defaultCarCount;
    [SerializeField] private int cityCarCount = 8;
    [SerializeField] private int carsPerDistrict = 2;
    [SerializeField] private float cityRadius = 150f;
    [SerializeField] private float defaultSpeed = 8f;

    public event Action<Transform> HornHonked;

    private readonly List<TrafficCar> cars = new List<TrafficCar>();
    private readonly List<Vector3[]> cityLoops = new List<Vector3[]>();
    private readonly Collider[] nearby = new Collider[8];
    private ActionPlayerController player;
    private bool night;
    private float nextStream;

    private void Start()
    {
        player = FindAnyObjectByType<ActionPlayerController>();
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

            cityLoops.AddRange(CityMap.TrafficLoops());
            Vector3 centre = player != null ? player.transform.position : Vector3.zero;
            for (int i = 0; i < cityCarCount; i++)
            {
                TrafficCar car = Create(cityLoops[0], 1, centre + Vector3.down * 200f, defaultSpeed * 1.1f * Random.Range(0.85f, 1.15f));
                car.Streams = true;
                car.gameObject.SetActive(false);
            }
        }

        night = CityClock.IsNight;
        ApplyHeadlights();
    }

    private void Update()
    {
        if (night != CityClock.IsNight)
        {
            night = CityClock.IsNight;
            ApplyHeadlights();
        }

        if (player == null || cityLoops.Count == 0 || Time.time < nextStream) return;

        nextStream = Time.time + 0.4f;
        Vector3 centre = player.transform.position;
        int allowed = AliveDistricts() * carsPerDistrict;
        for (int i = 0; i < cars.Count; i++)
        {
            TrafficCar car = cars[i];
            float distance = Vector3.Distance(car.transform.position, centre);
            if (car.Streams)
            {
                bool dark = !DistrictLife.IsAlive(CityMap.DistrictAt(car.transform.position));
                if (car.gameObject.activeSelf && (i >= allowed || dark) && distance > 60f) car.gameObject.SetActive(false);
                if (!car.gameObject.activeSelf)
                {
                    if (i >= allowed || !TryFindSpot(centre, 70f, out Vector3[] road, out int toward, out Vector3 at)) continue;

                    car.gameObject.SetActive(true);
                    car.MoveTo(road, toward, at);
                    return;
                }
            }

            car.SetHeadlights(night && distance < 70f);   // Real spot lights only where they can be seen.
            if (car.Streams && distance > cityRadius * 1.25f &&
                TryFindSpot(centre, cityRadius * 0.65f, out Vector3[] points, out int next, out Vector3 position))
            {
                car.MoveTo(points, next, position);
                return;   // One move per tick is plenty.
            }
        }
    }

    /// <summary>A free piece of road between the two distances from the centre.</summary>
    private bool TryFindSpot(Vector3 centre, float minimum, out Vector3[] points, out int next, out Vector3 position)
    {
        for (int attempt = 0; attempt < 30; attempt++)
        {
            points = cityLoops[Random.Range(0, cityLoops.Count)];
            int from = Random.Range(0, points.Length);
            next = (from + 1) % points.Length;
            position = Vector3.Lerp(points[from], points[next], Random.Range(0.03f, 0.97f));
            float distance = Vector3.Distance(position, centre);
            if (distance < minimum || distance > cityRadius || !DistrictLife.IsAlive(CityMap.DistrictAt(position))) continue;

            // Ignores the road itself, which sits below the test sphere.
            if (Physics.OverlapSphereNonAlloc(position + Vector3.up * 5.6f, 5f, nearby, ~0,
                    QueryTriggerInteraction.Ignore) == 0) return true;
        }

        points = null;
        next = 0;
        position = default;
        return false;
    }

    private static int AliveDistricts()
    {
        int alive = 0;
        foreach (CityDistrict district in DistrictLife.Captive)
        {
            if (DistrictLife.IsAlive(district)) alive++;
        }

        return alive;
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
            Create(points, next, position, speed * Random.Range(0.85f, 1.15f));
        }
    }

    private TrafficCar Create(Vector3[] points, int next, Vector3 position, float speed)
    {
        GameObject go = new GameObject("TrafficCar");
        go.transform.SetParent(transform, false);
        go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(points[next] - position));
        TrafficCar car = go.AddComponent<TrafficCar>();
        car.Initialise(this, points, next, speed);
        cars.Add(car);
        return car;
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

        rig = ProceduralCar.Build(transform, Random.value < 0.82f ? "Dayrunner" : "TramTug",
            ProceduralCar.StreetPaints[Random.Range(0, ProceduralCar.StreetPaints.Length)]);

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

        if (!TryGetComponent(out LODGroup _))   // The stand-in car has none: skip all its parts at once when far.
        {
            LODGroup group = gameObject.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(0.015f, GetComponentsInChildren<Renderer>()) });
            group.RecalculateBounds();
        }
    }

    /// <summary>True for city cars that may be moved to a road closer to the player.</summary>
    public bool Streams { get; set; }

    /// <summary>Carries on from another road, out of the player's sight.</summary>
    public void MoveTo(Vector3[] lanePoints, int nextPoint, Vector3 at)
    {
        points = lanePoints;
        next = nextPoint;
        position = at;
        speed = cruise;
        blockedFor = 0f;
        Quaternion rotation = Quaternion.LookRotation(points[next] - at);
        transform.SetPositionAndRotation(at, rotation);
        body.position = at;
        body.rotation = rotation;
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
            wheel.Rotate(speed / rig.WheelRadius * Mathf.Rad2Deg * delta, 0f, 0f, Space.Self);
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
