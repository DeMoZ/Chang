using Unity.Services.Authentication;

namespace Chang.Games
{
    public static class PlayerAccountState
    {
        public static bool IsGuest
        {
            get
            {
                IAuthenticationService auth =AuthenticationService.Instance;

                if (!auth.IsSignedIn)
                {
                    return true;
                }

                PlayerInfo info = auth.PlayerInfo;
                return info == null || (string.IsNullOrEmpty(info.Username) && (info.Identities == null || info.Identities.Count == 0));
            }
        }
    }
}
