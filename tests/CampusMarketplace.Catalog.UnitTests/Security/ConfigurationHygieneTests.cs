using System.Text.Json;
using System.Text.RegularExpressions;

namespace CampusMarketplace.Catalog.UnitTests.Security
{
    // Secrets stay out of source control and out of client-side code: every committed settings file and the
    // Keycloak realm export are scanned, so adding a literal credential fails the build rather than a review.
    public class ConfigurationHygieneTests
    {
        private static readonly Regex SecretKey = new("password|passwd|pwd|secret|apikey|api_key|privatekey|accesskey|token$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex CredentialInConnectionString = new(@"(^|;)\s*(password|pwd|user id|uid)\s*=", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static TheoryData<string> SettingsFiles()
        {
            var data = new TheoryData<string>();
            foreach (var file in Directory.EnumerateFiles(Path.Combine(Root(), "src"), "appsettings*.json", SearchOption.AllDirectories)
                .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")))
            {
                data.Add(Path.GetRelativePath(Root(), file));
            }

            return data;
        }

        [Fact]
        public void SettingsFiles_AreFound()
        {
            Assert.True(SettingsFiles().Count >= 4);
        }

        [Theory]
        [MemberData(nameof(SettingsFiles))]
        public void SettingsFile_HoldsNoCredentialValues(string relativePath)
        {
            using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root(), relativePath)));

            var offenders = Walk(document.RootElement, "").Where(entry => SecretKey.IsMatch(entry.Path.Split(':').Last()) && !string.IsNullOrWhiteSpace(entry.Value)).ToList();

            Assert.True(offenders.Count == 0, $"{relativePath} has credential-like values: {string.Join(", ", offenders.Select(o => o.Path))}");
        }

        [Theory]
        [MemberData(nameof(SettingsFiles))]
        public void SettingsFile_ConnectionStringsUseIntegratedSecurityNotACredential(string relativePath)
        {
            using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root(), relativePath)));

            var offenders = Walk(document.RootElement, "")
                .Where(entry => entry.Path.Contains("ConnectionStrings", StringComparison.OrdinalIgnoreCase) && CredentialInConnectionString.IsMatch(entry.Value))
                .ToList();

            Assert.True(offenders.Count == 0, $"{relativePath} embeds a credential in a connection string: {string.Join(", ", offenders.Select(o => o.Path))}");
        }

        [Fact]
        public void ClientSettings_ContainNoClientSecret()
        {
            var clientSettings = Directory.EnumerateFiles(Path.Combine(Root(), "src", "CampusMarketplace.Client"), "appsettings*.json").ToList();

            Assert.NotEmpty(clientSettings);
            foreach (var file in clientSettings)
            {
                Assert.DoesNotContain("secret", File.ReadAllText(file), StringComparison.OrdinalIgnoreCase);
            }
        }

        [Fact]
        public void KeycloakRealmExport_HasNoSecretsOrPasswords()
        {
            using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root(), "deploy", "keycloak", "campusly-realm.json")));

            var offenders = Walk(document.RootElement, "")
                .Where(entry => Regex.IsMatch(entry.Path.Split(':').Last(), "^(secret|clientSecret|password)$", RegexOptions.IgnoreCase) && !string.IsNullOrWhiteSpace(entry.Value))
                .ToList();

            // Dev users are listed without passwords; they are set in the Keycloak admin console.
            if (document.RootElement.TryGetProperty("users", out var users))
            {
                Assert.All(users.EnumerateArray(), user => Assert.False(user.TryGetProperty("credentials", out _), "A realm user carries credentials."));
            }

            Assert.Empty(offenders);
        }

        [Fact]
        public void KeycloakCompose_TakesTheAdminPasswordFromTheEnvironment()
        {
            var compose = File.ReadAllText(Path.Combine(Root(), "deploy", "keycloak", "docker-compose.yml"));

            Assert.Matches(@"KC_BOOTSTRAP_ADMIN_PASSWORD:\s*\$\{KEYCLOAK_ADMIN_PASSWORD:\?", compose);
        }

        [Fact]
        public void Gitignore_ExcludesEnvFilesAndUploadedImages()
        {
            var gitignore = File.ReadAllLines(Path.Combine(Root(), ".gitignore")).Select(l => l.Trim()).ToList();

            Assert.Contains(".env", gitignore);
            Assert.Contains("App_Data/", gitignore);
        }

        [Fact]
        public void NoEnvFileOrPrivateKeyIsTrackedByGit()
        {
            var tracked = TrackedFiles();
            if (tracked is null)
            {
                return;
            }

            var offenders = tracked
                .Where(f => Path.GetFileName(f) is ".env" || f.EndsWith(".pfx", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".pem", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".key", StringComparison.OrdinalIgnoreCase))
                .ToList();

            Assert.Empty(offenders);
        }

        // Null when git is not available (for example a source archive), so the check never blocks a build there.
        private static List<string>? TrackedFiles()
        {
            try
            {
                using var git = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("git", "ls-files")
                {
                    WorkingDirectory = Root(),
                    RedirectStandardOutput = true,
                    UseShellExecute = false
                });
                var output = git!.StandardOutput.ReadToEnd();
                git.WaitForExit();
                return git.ExitCode == 0 ? output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()).ToList() : null;
            }
            catch (System.ComponentModel.Win32Exception)
            {
                return null;
            }
        }

        private static IEnumerable<(string Path, string Value)> Walk(JsonElement element, string path)
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.Object:
                    foreach (var property in element.EnumerateObject())
                    {
                        foreach (var entry in Walk(property.Value, path.Length == 0 ? property.Name : $"{path}:{property.Name}"))
                        {
                            yield return entry;
                        }
                    }

                    break;
                case JsonValueKind.Array:
                    var index = 0;
                    foreach (var item in element.EnumerateArray())
                    {
                        foreach (var entry in Walk(item, $"{path}:{index++}"))
                        {
                            yield return entry;
                        }
                    }

                    break;
                case JsonValueKind.String:
                    yield return (path, element.GetString() ?? string.Empty);
                    break;
            }
        }

        private static string Root()
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "CampusMarketplace.sln")))
            {
                directory = directory.Parent;
            }

            return directory?.FullName ?? throw new InvalidOperationException("Could not find CampusMarketplace.sln above the test output.");
        }
    }
}
