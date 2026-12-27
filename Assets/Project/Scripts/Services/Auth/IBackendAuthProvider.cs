using System.Threading.Tasks;

namespace Chang.Services.Auth
{
    public interface IBackendAuthProvider
    {
        string Id { get; }
        bool IsSupported { get; }
        Task<ExternalAuthCredential> RequestCredentialAsync();
    }
}
