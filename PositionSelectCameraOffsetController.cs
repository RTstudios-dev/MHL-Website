using System;
using System.Collections.Generic;
using UnityEngine;
using UnityObject = UnityEngine.Object;

namespace TinyBarnMHL
{
	// Continuously checks which rink prefab RinkSpawnBehaviour currently has spawned
	// (SqaureRink / Smallrink / CircleRink) and offsets "Team Blue Position Select Camera"
	// and "Team Red Position Select Camera" inward along their own forward axis by an
	// amount specific to that rink type. Re-acquires the cameras automatically whenever
	// the rink is deleted/respawned (e.g. via the watchdog in RinkSpawnBehaviour), so it
	// never double-applies the offset to the same instance.
	public class PositionSelectCameraOffsetController : MonoBehaviour
	{
		private const string BlueCameraName = "Team Blue Position Select Camera";
		private const string RedCameraName = "Team Red Position Select Camera";
		private const string GoalieCameraName = "Goalie Position Select Camera";
		private const string AlternateGoalieCameraName = "Goalie Camera";

		private static readonly string[] KnownCameraNames =
		{
			BlueCameraName,
			RedCameraName,
			GoalieCameraName,
			AlternateGoalieCameraName,
			"Team Goal Position Select Camera",
			"Goal Position Select Camera",
			"Goalie Selection Camera"
		};

		// Inward offset amounts per rink type.
		private const float SqaureRinkOffset = 20f;
		private const float SmallRinkOffset = 10f;
		private const float CircleRinkOffset = 15f;

		private const float CheckIntervalSeconds = 0.5f;
		private float nextCheckTime;

		private readonly List<TrackedCamera> trackedCameras = new List<TrackedCamera>();

		// Which rink (by RinkContext.ActiveRinkName) we last attempted to
		// (re-)acquire missing camera Transforms for. Null means "never
		// attempted since this component was last enabled" — see the
		// acquisition-gating comment in Update() for why this exists.
		private string lastAcquisitionAttemptRinkName;

		private void OnEnable()
		{
			nextCheckTime = 0f;
			// Force one fresh acquisition attempt on the next tick regardless of
			// which rink is active — covers both "rink actually changed while we
			// were disabled" and "same rink, but we were disabled/re-enabled"
			// (e.g. the locker_room enable/disable toggle in Class1.HandleScene),
			// since either case can leave trackedCameras holding stale/cleared
			// Transform references.
			lastAcquisitionAttemptRinkName = null;
			RefreshTrackedCameras();
		}

		private void OnDisable()
		{
			for (int i = 0; i < this.trackedCameras.Count; i++)
			{
				ResetTracked(this.trackedCameras[i]);
			}
		}

		private void Update()
		{
			if (Time.time < this.nextCheckTime) return;
			this.nextCheckTime = Time.time + CheckIntervalSeconds;

			// FIX: this used to fall back to GetOffsetForPresentRink(), a full-scene
			// FindObjectsByType<Transform> scan, whenever RinkSpawnBehaviour's
			// SelectedRinkName didn't resolve to a known offset (e.g. right after a
			// rink switch, before the coroutine finished). RinkContext.ActiveRinkName
			// is only ever set once a rink has actually finished spawning, so it's a
			// strictly more reliable source than SelectedRinkName (which is set
			// optimistically before the spawn coroutine runs) — no scanning fallback
			// is needed at all.
			string activeRinkName = RinkContext.ActiveRinkName;
			float? offsetAmount = GetOffsetForRink(activeRinkName);
			if (offsetAmount == null) return;

			RefreshTrackedCameras();

			// FIX: ApplyInwardOffset used to run FindTransformByName — another
			// full-scene FindObjectsByType<Transform> scan — for every tracked
			// camera name that hadn't been found yet, on EVERY tick. Since several
			// of the KnownCameraNames entries don't exist on most rinks (only Blue/
			// Red Position Select Camera are confirmed present in practice), that
			// meant multiple full-scene scans every 0.5s, forever, for cameras that
			// were never going to appear. A camera that's missing for the CURRENT
			// rink instance isn't going to appear on a later tick for that same
			// instance, so only retry acquisition when the active rink has actually
			// changed since the last attempt (or right after this component was
			// (re-)enabled, per lastAcquisitionAttemptRinkName being reset there).
			bool rinkChangedSinceLastAcquisitionAttempt =
				!string.Equals(activeRinkName, this.lastAcquisitionAttemptRinkName, StringComparison.OrdinalIgnoreCase);

			for (int i = 0; i < this.trackedCameras.Count; i++)
			{
				TrackedCamera tracked = this.trackedCameras[i];
				bool allowAcquisitionAttempt = tracked.CachedTransform == null && rinkChangedSinceLastAcquisitionAttempt;
				ApplyInwardOffset(tracked, offsetAmount.Value, allowAcquisitionAttempt);
			}

			if (rinkChangedSinceLastAcquisitionAttempt)
			{
				this.lastAcquisitionAttemptRinkName = activeRinkName;
			}
		}

		private void RefreshTrackedCameras()
		{
			for (int i = 0; i < KnownCameraNames.Length; i++)
			{
				string cameraName = KnownCameraNames[i];
				if (TryGetTrackedCamera(cameraName, out TrackedCamera trackedCamera))
				{
					continue;
				}

				trackedCameras.Add(new TrackedCamera(cameraName));
			}
		}

		private bool TryGetTrackedCamera(string cameraName, out TrackedCamera trackedCamera)
		{
			for (int i = 0; i < this.trackedCameras.Count; i++)
			{
				if (string.Equals(this.trackedCameras[i].ObjectName, cameraName, StringComparison.OrdinalIgnoreCase))
				{
					trackedCamera = this.trackedCameras[i];
					return true;
				}
			}

			trackedCamera = null;
			return false;
		}

		private static float? GetOffsetForRink(string rinkName)
		{
			if (string.IsNullOrEmpty(rinkName)) return null;

			if (rinkName.IndexOf("Sqaure", StringComparison.OrdinalIgnoreCase) >= 0)
				return SqaureRinkOffset;

			if (rinkName.IndexOf("Circle", StringComparison.OrdinalIgnoreCase) >= 0)
				return CircleRinkOffset;

			if (rinkName.IndexOf("Small", StringComparison.OrdinalIgnoreCase) >= 0)
				return SmallRinkOffset;

			// Unrecognised/unset rink name — leave cameras alone rather than guess.
			return null;
		}

		private static void ApplyInwardOffset(TrackedCamera tracked, float offsetAmount, bool allowAcquisitionAttempt)
		{
			// Unity's fake-null: if the previous instance was destroyed (rink respawn),
			// CachedTransform will compare equal to null here even though the C# reference isn't.
			if (tracked.CachedTransform == null)
			{
				if (!allowAcquisitionAttempt) return; // already tried for this rink instance — don't rescan the scene again until it changes

				Transform found = FindTransformByName(tracked.ObjectName);
				if (found == null) return; // genuinely not present on this rink — nothing to do until the rink changes

				tracked.CachedTransform = found;
				tracked.BaseLocalPosition = found.localPosition;
				tracked.BaseCaptured = true;

				Debug.Log(string.Format(
					"[TinyBarnStubby] PositionSelectCameraOffsetController: captured base local position for '{0}'.",
					tracked.ObjectName));
			}

			if (!tracked.BaseCaptured) return;

			// The game's selection UI projects world points through the active camera (Camera.main.WorldToScreenPoint)
			// and then into the root panel. To keep those button positions stable, the offset must be applied in the
			// camera's local space relative to its parent transform rather than by rebasing the camera in world space.
			Vector3 localForward = Vector3.ProjectOnPlane(tracked.CachedTransform.localRotation * Vector3.forward, Vector3.up);
			Vector3 desiredLocal = tracked.BaseLocalPosition;
			if (localForward.sqrMagnitude > 0.0001f)
			{
				desiredLocal += localForward.normalized * offsetAmount;
			}
			tracked.CachedTransform.localPosition = desiredLocal;
		}

		private static Transform FindTransformByName(string objectName)
		{
			foreach (Transform t in UnityObject.FindObjectsByType<Transform>(FindObjectsInactive.Include))
			{
				if (t != null && string.Equals(t.name, objectName, StringComparison.OrdinalIgnoreCase))
					return t;
			}
			return null;
		}

		private static void ResetTracked(TrackedCamera tracked)
		{
			if (tracked.CachedTransform != null && tracked.BaseCaptured)
			{
				tracked.CachedTransform.localPosition = tracked.BaseLocalPosition;
			}

			tracked.CachedTransform = null;
			tracked.BaseCaptured = false;
		}

		private class TrackedCamera
		{
			public readonly string ObjectName;
			public Transform CachedTransform;
			public Vector3 BaseLocalPosition;
			public bool BaseCaptured;

			public TrackedCamera(string objectName)
			{
				this.ObjectName = objectName;
			}
		}
	}
}
