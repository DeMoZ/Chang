using Chang.Editor.Build;
using NUnit.Framework;

namespace Chang.Editor.Tests
{
    public class AndroidKeystorePasswordTests
    {
        [TestCase("test-password\n", "test-password")]
        [TestCase("test-password\r\n", "test-password")]
        [TestCase("p w \n", "p w ")]
        [TestCase("", null)]
        [TestCase("\n", null)]
        [TestCase("\r\n", null)]
        [TestCase(null, null)]
        public void ParseSecurityOutput_ReturnsPassword(string stdout, string expected)
        {
            Assert.AreEqual(expected, AndroidKeystorePassword.ParseSecurityOutput(stdout));
        }

        [TestCase(false, "test-password", "test-password", false)]
        [TestCase(false, "", "", false)]
        [TestCase(true, "test-password", "test-password", false)]
        [TestCase(true, "test-password", "", true)]
        [TestCase(true, "", "test-password", true)]
        [TestCase(true, "", "", true)]
        public void ShouldReadKeychain_DependsOnTypedPasswords(bool useCustomKeystore, string keystorePass, string keyaliasPass, bool expected)
        {
            Assert.AreEqual(expected, AndroidKeystorePassword.ShouldReadKeychain(useCustomKeystore, keystorePass, keyaliasPass));
        }
    }
}
