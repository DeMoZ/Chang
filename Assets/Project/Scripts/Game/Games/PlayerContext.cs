using Chang.Services;
using KruChaang.Games;
using Unity.Services.Authentication;
using Zenject;

namespace Chang.Games
{
    public class PlayerContext : IPlayerContext
    {
        private readonly ProfileService _profileService;

        [Inject]
        public PlayerContext(ProfileService profileService)
        {
            _profileService = profileService;
        }

        public bool IsGuest
        {
            get
            {
                IAuthenticationService auth = AuthenticationService.Instance;

                if (!auth.IsSignedIn)
                {
                    return true;
                }

                PlayerInfo info = auth.PlayerInfo;
                return info == null || (string.IsNullOrEmpty(info.Username) && (info.Identities == null || info.Identities.Count == 0));
            }
        }

        public string NativeLanguage => _profileService.ProfileData.NativeLanguage.ToString();

        public string LearnLanguage => _profileService.ProfileData.LearnLanguage.ToString();
    }
}
