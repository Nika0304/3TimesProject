using System;
using UnityEngine;

namespace ThreeTimes.AR
{
    /// <summary>
    /// Legătura dintre hartă (lat/lon) și lumea AR, fără ancore: din poziția și orientarea camerei pe glob (ARCore
    /// Geospatial: Fix + EunRotation) și din poziția ei în lumea AR. Orientarea și poziția se netezesc, ca ce punem
    /// să nu tremure. Coordonatele „de hartă” sunt metri față de un punct de referință (x = est, y = nord).
    /// Folosită de Orașul visat (DreamManager); drumul traseelor are aceeași logică în RouteTrail.
    /// </summary>
    public class GeoFrame
    {
        const float EyeHeight = 1.45f;

        readonly double trustHorizontal, trustYaw;
        double refLat, refLon, cosRef;
        bool hasRef;

        public bool Ok { get; private set; }
        /// <summary>Rotirea hărții în lumea AR (în jurul verticalei), în grade.</summary>
        public float Yaw { get; private set; }
        /// <summary>Punctul de pe hartă unde e originea lumii AR.</summary>
        public Vector2 Origin { get; private set; }
        /// <summary>Pământul (y în lumea AR), ~1,45 m sub cameră, mediat lent.</summary>
        public float GroundY { get; private set; }
        bool hasGround;

        public GeoFrame(double trustHorizontal = 15, double trustYaw = 20)
        {
            this.trustHorizontal = trustHorizontal;
            this.trustYaw = trustYaw;
        }

        /// <summary>Uită tot (o sesiune AR nouă are altă origine).</summary>
        public void Reset()
        {
            Ok = false;
            hasRef = false;
            hasGround = false;
        }

        public Vector2 ToMap(double lat, double lon) =>
            new Vector2((float)((lon - refLon) * cosRef * 111320.0), (float)((lat - refLat) * 110574.0));

        public void ToGeo(Vector2 p, out double lat, out double lon)
        {
            lat = refLat + p.y / 110574.0;
            lon = refLon + p.x / (cosRef * 111320.0);
        }

        public Vector3 MapToWorld(Vector2 p, float y)
        {
            Vector2 d = p - Origin;
            Vector3 w = Quaternion.Euler(0f, Yaw, 0f) * new Vector3(d.x, 0f, d.y);
            return new Vector3(w.x, y, w.z);
        }

        public Vector2 WorldToMap(Vector3 w)
        {
            Vector3 m = Quaternion.Euler(0f, -Yaw, 0f) * new Vector3(w.x, 0f, w.z);
            return Origin + new Vector2(m.x, m.z);
        }

        /// <summary>Unde e harta în lumea AR (poziția originii ei pe pământ și rotirea): pentru un părinte comun.</summary>
        public void Place(Transform t, float lift = 0f)
        {
            t.SetPositionAndRotation(MapToWorld(Vector2.zero, GroundY + lift), Quaternion.Euler(0f, Yaw, 0f));
        }

        /// <summary>Încotro privește camera pe glob (0 = nord, 90 = est), sau null.</summary>
        public static float? Heading(GeoFix f)
        {
            Vector3 fe = f.EunRotation * Vector3.forward; fe.y = 0f;
            if (fe.sqrMagnitude < 0.09f) { fe = f.EunRotation * Vector3.up; fe.y = 0f; }
            if (fe.sqrMagnitude < 0.09f) return null;
            return Mathf.Atan2(fe.x, fe.z) * Mathf.Rad2Deg;
        }

        /// <summary>O dată pe cadru. Întoarce true dacă legătura e bună (acum sau de mai înainte).</summary>
        public bool Update(GeospatialTracker tracker, Camera cam)
        {
            if (cam == null || tracker == null) return Ok;
            float y = cam.transform.position.y - EyeHeight;
            if (!hasGround) { GroundY = y; hasGround = true; }
            else GroundY = Mathf.Lerp(GroundY, y, 1f - Mathf.Exp(-Time.deltaTime * 0.3f));

            var fixOrNull = tracker.Fix;
            if (!fixOrNull.HasValue) return Ok;
            var f = fixOrNull.Value;
            if (!hasRef)
            {
                refLat = f.Latitude;
                refLon = f.Longitude;
                cosRef = Math.Cos(refLat * Math.PI / 180.0);
                hasRef = true;
            }
            if (f.HorizontalAccuracy > trustHorizontal || f.YawAccuracy > trustYaw) return Ok;

            Vector3 fw = cam.transform.forward; fw.y = 0f;
            Vector3 fe = f.EunRotation * Vector3.forward; fe.y = 0f;
            if (fw.sqrMagnitude < 0.09f || fe.sqrMagnitude < 0.09f)
            {
                fw = cam.transform.up; fw.y = 0f;
                fe = f.EunRotation * Vector3.up; fe.y = 0f;
                if (fw.sqrMagnitude < 0.09f || fe.sqrMagnitude < 0.09f) return Ok;
            }
            float targetYaw = Mathf.Atan2(fw.x, fw.z) * Mathf.Rad2Deg - Mathf.Atan2(fe.x, fe.z) * Mathf.Rad2Deg;
            Vector2 me = ToMap(f.Latitude, f.Longitude);
            Vector3 c = cam.transform.position;

            if (!Ok)
            {
                Yaw = targetYaw;
                Origin = me - Rotate(new Vector2(c.x, c.z), -Yaw);
                Ok = true;
                return true;
            }
            float trust = Mathf.Clamp01((float)(1.0 - f.HorizontalAccuracy / trustHorizontal));
            float k = 1f - Mathf.Exp(-Time.deltaTime * Mathf.Lerp(0.3f, 1.2f, trust));
            Yaw = Mathf.LerpAngle(Yaw, targetYaw, k);
            Vector2 targetOrigin = me - Rotate(new Vector2(c.x, c.z), -Yaw);
            Origin = (targetOrigin - Origin).sqrMagnitude > 25f * 25f ? targetOrigin : Vector2.Lerp(Origin, targetOrigin, k * 0.8f);
            return true;
        }

        static Vector2 Rotate(Vector2 v, float degrees)
        {
            float r = degrees * Mathf.Deg2Rad, cs = Mathf.Cos(r), sn = Mathf.Sin(r);
            return new Vector2(v.x * cs + v.y * sn, -v.x * sn + v.y * cs);
        }
    }
}
