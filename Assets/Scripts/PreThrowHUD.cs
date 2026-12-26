using UnityEngine;
using UnityEngine.UI;

namespace DiscGolfTour
{
    /// <summary>
    /// Top-left uGUI Shot Setup panel binding Disc selection, live Aim readout,
    /// Power %, Hyzer Angle, and Throw/Reset actions to <see cref="ThrowTestController"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public class PreThrowHUD : MonoBehaviour
    {
        [Header("Controller")]
        [SerializeField] private ThrowTestController throwController;
        [SerializeField] private Text panelHeaderText;

        [Header("Camera Buttons")]
        [SerializeField] private Button behindCamButton;
        [SerializeField] private Button westCamButton;
        [SerializeField] private Button topCamButton;

        [Header("Disc Selector")]
        [SerializeField] private Button prevDiscButton;
        [SerializeField] private Button nextDiscButton;
        [SerializeField] private Image discSwatchImage;
        [SerializeField] private Text discTitleText;
        [SerializeField] private Text discNumbersText;

        [Header("Aim & Shot Sliders")]
        [SerializeField] private Text aimValueText;
        [SerializeField] private Slider powerSlider;
        [SerializeField] private Text powerValueText;
        [SerializeField] private Slider hyzerSlider;
        [SerializeField] private Text hyzerValueText;

        [Header("Actions & Carry Summary")]
        [SerializeField] private Button actionButton;
        [SerializeField] private Text actionButtonText;
        [SerializeField] private Button resetButton;
        [SerializeField] private Text flightSummaryText;

        private bool _suppressCallbacks;

        private void OnEnable()
        {
            EnsureReferences();
            RegisterListeners();
            SyncFromController();
        }

        private void OnDisable()
        {
            UnregisterListeners();
        }

        private void Update()
        {
            SyncFromController();
        }

        private void RegisterListeners()
        {
            UnregisterListeners();

            if (behindCamButton != null) behindCamButton.onClick.AddListener(OnBehindCamClicked);
            if (westCamButton != null) westCamButton.onClick.AddListener(OnWestCamClicked);
            if (topCamButton != null) topCamButton.onClick.AddListener(OnTopCamClicked);

            if (prevDiscButton != null) prevDiscButton.onClick.AddListener(OnPrevDiscClicked);
            if (nextDiscButton != null) nextDiscButton.onClick.AddListener(OnNextDiscClicked);

            if (powerSlider != null) powerSlider.onValueChanged.AddListener(OnPowerChanged);
            if (hyzerSlider != null) hyzerSlider.onValueChanged.AddListener(OnHyzerChanged);

            if (actionButton != null) actionButton.onClick.AddListener(OnActionClicked);
            if (resetButton != null) resetButton.onClick.AddListener(OnResetClicked);
        }

        private void UnregisterListeners()
        {
            if (behindCamButton != null) behindCamButton.onClick.RemoveListener(OnBehindCamClicked);
            if (westCamButton != null) westCamButton.onClick.RemoveListener(OnWestCamClicked);
            if (topCamButton != null) topCamButton.onClick.RemoveListener(OnTopCamClicked);

            if (prevDiscButton != null) prevDiscButton.onClick.RemoveListener(OnPrevDiscClicked);
            if (nextDiscButton != null) nextDiscButton.onClick.RemoveListener(OnNextDiscClicked);

            if (powerSlider != null) powerSlider.onValueChanged.RemoveListener(OnPowerChanged);
            if (hyzerSlider != null) hyzerSlider.onValueChanged.RemoveListener(OnHyzerChanged);

            if (actionButton != null) actionButton.onClick.RemoveListener(OnActionClicked);
            if (resetButton != null) resetButton.onClick.RemoveListener(OnResetClicked);
        }

        private void OnBehindCamClicked() => throwController?.SetCameraPreset(0);
        private void OnWestCamClicked() => throwController?.SetCameraPreset(1);
        private void OnTopCamClicked() => throwController?.SetCameraPreset(2);
        private void OnPrevDiscClicked() => throwController?.CycleDisc(-1);
        private void OnNextDiscClicked() => throwController?.CycleDisc(1);
        private void OnActionClicked() => throwController?.AdvanceThrowAction();
        private void OnResetClicked() => throwController?.ResetDisc();

        private void OnPowerChanged(float value)
        {
            if (!_suppressCallbacks && throwController != null)
            {
                throwController.IntendedPowerPercent = value;
            }
        }

        private void OnHyzerChanged(float value)
        {
            if (!_suppressCallbacks && throwController != null)
            {
                throwController.IntendedHyzerAngleDeg = value;
            }
        }

        private void SyncFromController()
        {
            if (throwController == null)
            {
                return;
            }

            bool isPreThrow = throwController.Phase == ThrowTestController.GameplayPhase.PreThrow;
            bool isPutt = throwController.IsPuttingMode;

            if (panelHeaderText != null)
            {
                panelHeaderText.text = isPutt ? "PUTT SETUP" : "SHOT SETUP";
            }

            _suppressCallbacks = true;
            if (powerSlider != null)
            {
                powerSlider.SetValueWithoutNotify(throwController.IntendedPowerPercent);
                powerSlider.interactable = isPreThrow;
            }

            if (hyzerSlider != null)
            {
                hyzerSlider.SetValueWithoutNotify(throwController.IntendedHyzerAngleDeg);
                hyzerSlider.interactable = isPreThrow;
            }
            _suppressCallbacks = false;

            if (prevDiscButton != null) prevDiscButton.interactable = isPreThrow;
            if (nextDiscButton != null) nextDiscButton.interactable = isPreThrow;

            DiscPreset disc = throwController.SelectedDisc;
            if (discSwatchImage != null) discSwatchImage.color = disc.DiscColor;
            if (discTitleText != null) discTitleText.text = disc.Name;
            if (discNumbersText != null) discNumbersText.text = disc.FlightNumbersLabel;

            if (aimValueText != null)
            {
                if (throwController.ActiveCameraPreset != 0)
                {
                    aimValueText.text = "Use Behind Cam";
                }
                else
                {
                    float yaw = throwController.IntendedAimYawDeg;
                    float launch = throwController.IntendedLaunchAngleDeg;
                    string yawPart = Mathf.Abs(yaw) < 0.25f
                        ? "Center"
                        : (yaw < 0f ? $"{-yaw:0.0}\u00B0 L" : $"{yaw:0.0}\u00B0 R");
                    string launchPart = Mathf.Abs(launch) < 0.15f
                        ? "0.0\u00B0 Flat"
                        : (launch > 0f ? $"{launch:0.0}\u00B0 Up" : $"{-launch:0.0}\u00B0 Down");
                    aimValueText.text = $"{yawPart}  \u2022  {launchPart}";
                }
            }

            if (powerValueText != null)
            {
                powerValueText.text = $"{Mathf.RoundToInt(throwController.IntendedPowerPercent)}%";
            }

            if (hyzerValueText != null)
            {
                float hyzer = throwController.IntendedHyzerAngleDeg;
                hyzerValueText.text = Mathf.Abs(hyzer) < 0.25f
                    ? "Flat (0\u00B0)"
                    : (hyzer > 0f ? $"{hyzer:0.0}\u00B0 Hyzer" : $"{-hyzer:0.0}\u00B0 Anhyzer");
            }

            if (actionButton != null && actionButtonText != null)
            {
                switch (throwController.Phase)
                {
                    case ThrowTestController.GameplayPhase.PreThrow:
                        actionButton.interactable = true;
                        actionButtonText.text = isPutt ? "Start Putt (Space)" : "Start Throw (Space)";
                        break;
                    case ThrowTestController.GameplayPhase.MeterSeeSaw:
                        actionButton.interactable = true;
                        actionButtonText.text = "Tap 1: Lock Angle";
                        break;
                    case ThrowTestController.GameplayPhase.MeterTiming:
                        actionButton.interactable = true;
                        actionButtonText.text = isPutt ? "Tap: Release Putt" : "Tap 2: Release";
                        break;
                    case ThrowTestController.GameplayPhase.Landed:
                        actionButton.interactable = false;
                        actionButtonText.text = "Landed";
                        break;
                    default:
                        actionButton.interactable = false;
                        actionButtonText.text = "In Flight...";
                        break;
                }
            }

            if (flightSummaryText != null)
            {
                if (throwController.HasFlightSummary)
                {
                    flightSummaryText.text =
                        $"Went: {throwController.LastDistanceM:0.0} m  \u2022  To Pin: {throwController.LastToPinM:0.0} m  \u2022  Apex: {throwController.LastApexM:0.0} m";
                }
                else
                {
                    int currentShot = throwController.ShotsTakenThisHole + 1;
                    string lieLabel = currentShot == 1 ? "Tee" : $"Shot {currentShot}";
                    string modeSuffix = isPutt ? " (Putt)" : string.Empty;
                    flightSummaryText.text = $"{lieLabel}{modeSuffix}  \u2022  {throwController.CurrentDistanceToPinM:0.0} m to Pin";
                }
            }
        }

        private void EnsureReferences()
        {
            if (throwController == null)
            {
                throwController = FindAnyObjectByType<ThrowTestController>();
            }

            if (panelHeaderText == null)
            {
                panelHeaderText = transform.Find("PanelHeader")?.GetComponent<Text>();
            }

            if (hyzerSlider != null)
            {
                hyzerSlider.minValue = ThrowTestController.MinHyzerAngleDeg;
                hyzerSlider.maxValue = ThrowTestController.MaxHyzerAngleDeg;
            }
        }
    }
}
