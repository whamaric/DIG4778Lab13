using PlayFab;
using PlayFab.ClientModels;

// Dummy email login strategy
public class EmailLogin : ILogin
{
    private readonly string email;
    private readonly string password;

    public EmailLogin(string email, string password)
    {
        this.email = email;
        this.password = password;
    }

    public void Login(System.Action<LoginResult> onSuccess, System.Action<PlayFabError> onFailure)
    {
        var request = new LoginWithEmailAddressRequest
        {
            Email = email,
            Password = password
        };
        PlayFabClientAPI.LoginWithEmailAddress(request, onSuccess, onFailure);
    }
}
