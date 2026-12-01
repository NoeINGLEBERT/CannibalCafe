using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class TownSettingsPanel : MonoBehaviour
{
    [Header("UI References")]

    [SerializeField] private TMP_InputField townNameInput;
    [SerializeField] private TMP_Text errorText;

    [SerializeField] private TMP_Text headerText;
    [SerializeField] private string[] subtitleTexts;

    [SerializeField] private Slider inhabitantsSlider;
    [SerializeField] private TMP_Text inhabitantsValueText;
    [SerializeField] private int[] minInhabitantsValues;
    [SerializeField] private int[] maxInhabitantsValues;

    [SerializeField] private Switch secretInviteToggle;

    private void OnEnable()
    {
        SetupFromPlayerCount();
        UpdateSliderText();
        errorText.gameObject.SetActive(false);
    }

    void SetupFromPlayerCount()
    {
        RoomSettings settings = LobbyFlowManager.Instance.roomData.settings;
        int playerCount = settings.playerCount;

        townNameInput.text = settings.townName ?? "";

        headerText.text = subtitleTexts[playerCount-2];

        inhabitantsSlider.minValue = minInhabitantsValues[playerCount - 2];
        inhabitantsSlider.maxValue = maxInhabitantsValues[playerCount - 2];

        inhabitantsSlider.value = settings.population > 0
            ? settings.population
            : inhabitantsSlider.minValue;

        secretInviteToggle.SetStateImmediate(settings.secretInvite);
    }

    public void OnSliderChanged()
    {
        UpdateSliderText();
    }

    void UpdateSliderText()
    {
        inhabitantsValueText.text = Mathf.RoundToInt(inhabitantsSlider.value).ToString();
    }

    public void ConfirmSettings()
    {
        string townName = townNameInput.text.Trim();

        if (string.IsNullOrEmpty(townName))
        {
            ShowError("Town name must be entered.");
            return;
        }

        var settings = LobbyFlowManager.Instance.roomData;

        settings.settings.townName = townName;
        settings.settings.population = Mathf.RoundToInt(inhabitantsSlider.value);
        settings.settings.secretInvite = secretInviteToggle.IsOn;

        //LobbyFlowManager.Instance.OpenCharacterPanel();

        FirebaseManager.Instance.CheckIfPathExists($"rooms/{townName}", exists =>
        {
            if (exists)
            {
                ShowError("Town name already taken.");
                return;
            }

            LobbyFlowManager.Instance.OpenCharacterPanel();
        });
    }

    public void ShowError(string error)
    {
        errorText.text = error;
        errorText.gameObject.SetActive(true);
    }

    public void Back()
    {
        LobbyFlowManager.Instance.OpenCreationPanel();
    }
}
