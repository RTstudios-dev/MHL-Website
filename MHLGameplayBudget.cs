using UnityEngine;
using UnityEngine.SceneManagement;

namespace TinyBarnMHL
{
    internal sealed class MHLGameplayBudget : MonoBehaviour
    {
        private const float PhaseCheckIntervalSeconds = 0.25f;
        private float _nextPhaseCheckTime;
        private bool _matchBudgetActive;

        private void OnEnable()
        {
            _nextPhaseCheckTime = 0f;
            ApplyPhaseBudget();
        }

        private void OnDisable()
        {
            if (_matchBudgetActive)
            {
                _matchBudgetActive = false;
                SetBudgetedComponentsEnabled(true);
            }
        }

        private void Update()
        {
            if (Time.unscaledTime < _nextPhaseCheckTime)
                return;

            _nextPhaseCheckTime = Time.unscaledTime + PhaseCheckIntervalSeconds;
            ApplyPhaseBudget();
        }

        private void ApplyPhaseBudget()
        {
            Scene activeScene = SceneManager.GetActiveScene();
            string sceneName = activeScene.IsValid()
                ? activeScene.name ?? string.Empty
                : string.Empty;

            if (sceneName.Equals("locker_room", System.StringComparison.OrdinalIgnoreCase))
            {
                if (_matchBudgetActive)
                {
                    _matchBudgetActive = false;
                    SetBudgetedComponentsEnabled(true);
                }
                return;
            }

            GameManager gameManager = MHLGameApi.GameManager;
            bool matchInProgress = gameManager != null && IsMatchInProgress(gameManager.Phase);
            if (matchInProgress == _matchBudgetActive)
                return;

            _matchBudgetActive = matchInProgress;
            SetBudgetedComponentsEnabled(!matchInProgress);
        }

        private static bool IsMatchInProgress(GamePhase phase)
        {
            return phase != GamePhase.None
                && phase != GamePhase.Warmup
                && phase != GamePhase.PreGame
                && phase != GamePhase.GameOver
                && phase != GamePhase.PostGame;
        }

        private void SetBudgetedComponentsEnabled(bool enabled)
        {
            SetEnabled<RinkVoteManager>(enabled);
            SetEnabled<GoalBackOffsetController>(enabled);
            SetEnabled<PositionSelectCameraOffsetController>(enabled);
            SetEnabled<MyMod.Scenery.SceneryRowCreator>(enabled);
        }

        private void SetEnabled<T>(bool enabled) where T : Behaviour
        {
            T component = GetComponent<T>();
            if (component != null)
                component.enabled = enabled;
        }
    }
}
