using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;

namespace Chang.Services
{
    public partial class ProfileService
    {
        private readonly CancellationTokenSource _cts = new();

        public async Task<bool> FlushLocalChangesAsync(CancellationToken ct = default)
        {
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token, ct);
            bool progressSaved = await SaveProgressWithResultAsync(linkedCts.Token);
            if (!progressSaved)
            {
                return false;
            }

            if (_playerProfile?.ProfileData != null)
            {
                return await _backendDataProvider.SaveProfileWithResultAsync(_playerProfile.ProfileData, linkedCts.Token);
            }

            return true;
        }
    }
}
