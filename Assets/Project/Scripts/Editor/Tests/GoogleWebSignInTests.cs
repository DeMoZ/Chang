using Chang.Services.Auth;
using NUnit.Framework;

namespace Chang.Editor.Tests
{
    public class GoogleWebSignInTests
    {
        [Test]
        public void ParseCredentialPayload_ParsesJsonWithTokenAndNonce()
        {
            var cred = GoogleWebSignIn.ParseCredentialPayload("{\"idToken\":\"jwt-abc\",\"nonce\":\"nonce-xyz\"}");
            Assert.IsNotNull(cred);
            Assert.AreEqual(GoogleSignInProvider.ProviderId, cred.Provider);
            Assert.AreEqual("jwt-abc", cred.Token);
            Assert.AreEqual("nonce-xyz", cred.Nonce);
        }

        [Test]
        public void ParseCredentialPayload_ParsesJsonWithoutNonce()
        {
            var cred = GoogleWebSignIn.ParseCredentialPayload("{\"idToken\":\"jwt-abc\"}");
            Assert.IsNotNull(cred);
            Assert.AreEqual("jwt-abc", cred.Token);
            Assert.IsNull(cred.Nonce);
        }

        [Test]
        public void ParseCredentialPayload_InvalidOrEmpty_ReturnsNull()
        {
            Assert.IsNull(GoogleWebSignIn.ParseCredentialPayload(null));
            Assert.IsNull(GoogleWebSignIn.ParseCredentialPayload(""));
            Assert.IsNull(GoogleWebSignIn.ParseCredentialPayload("{}"));
            Assert.IsNull(GoogleWebSignIn.ParseCredentialPayload("{bad json"));
        }
    }
}
