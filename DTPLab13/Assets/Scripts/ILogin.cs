using PlayFab;
using PlayFab.ClientModels; 

public interface ILogin
{
    void Login(System.Action<LoginResult> onSuccess, System.Action<PlayFabError> onFailure);
}