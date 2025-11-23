using PlayFab;
using PlayFab.ClientModels;
using UnityEngine;

// Manages choosing a login strategy; now a MonoBehaviour so Start runs.
public class PlayFabManager : MonoBehaviour
{
    private LoginManager loginManager;
    private const string savedEmailKey = "SavedEmail";
    private string userEmail;
    private string deviceID;

    private void Awake()
    {
        loginManager = new LoginManager();
        deviceID = SystemInfo.deviceUniqueIdentifier; // device id for custom login
    }

    private void Start()
    {
        // Auto-login with saved email if present (example only)
        if (PlayerPrefs.HasKey(savedEmailKey))
        {
            string savedEmail = PlayerPrefs.GetString(savedEmailKey);
            EmailLoginButtonClick(savedEmail, "SavedPassword"); // placeholder password
        }
    }

    // Trigger email login (placeholder implementation)
    public void EmailLoginButtonClick(string email, string password)
    {
        userEmail = email;
        loginManager.SetLoginMethod(new EmailLogin(email, password));
        loginManager.Login(OnLoginSuccess, OnLoginFailure);
    }

    // Trigger device ID login using existing DeviceLogin strategy
    public void DeviceIDLoginButtonClick()
    {
        loginManager.SetLoginMethod(new DeviceLogin(deviceID));
        loginManager.Login(OnLoginSuccess, OnLoginFailure);
    }

    private void OnLoginSuccess(LoginResult result)
    {
        Debug.Log("Login successful!");
        if (!string.IsNullOrEmpty(userEmail))
            PlayerPrefs.SetString(savedEmailKey, userEmail);
        LoadPlayerData(result.PlayFabId);
    }

    private void OnLoginFailure(PlayFabError error)
    {
        Debug.LogError("Login failed: " + error.ErrorMessage);
    }

    private void LoadPlayerData(string playFabId)
    {
        var request = new GetUserDataRequest { PlayFabId = playFabId };
        PlayFabClientAPI.GetUserData(request, OnDataSuccess, OnDataFailure);
    }

    private void OnDataSuccess(GetUserDataResult result)
    {
        Debug.Log("Player data loaded successfully.");
    }

    private void OnDataFailure(PlayFabError error)
    {
        Debug.LogError("Failed to load player data: " + error.GenerateErrorReport());
    }
}