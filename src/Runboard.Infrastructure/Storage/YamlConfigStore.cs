using System;
using System.IO;
using System.Threading.Tasks;
using Runboard.Core.Interfaces;
using Runboard.Core.Models;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace Runboard.Infrastructure.Storage
{
    public class YamlConfigStore : IConfigStore
    {
        private readonly string _configPath;
        private readonly ISerializer _serializer;
        private readonly IDeserializer _deserializer;

        public YamlConfigStore(string configPath)
        {
            _configPath = configPath;
            _serializer = new SerializerBuilder()
                .WithNamingConvention(CamelCaseNamingConvention.Instance)
                .Build();
            _deserializer = new DeserializerBuilder()
                .WithNamingConvention(CamelCaseNamingConvention.Instance)
                .Build();
        }

        public async Task<Config> LoadConfigAsync()
        {
            if (!File.Exists(_configPath))
            {
                var defaultConfig = CreateDefaultConfig();
                await SaveConfigAsync(defaultConfig);
                return defaultConfig;
            }

            var yaml = await File.ReadAllTextAsync(_configPath);
            var dto = _deserializer.Deserialize<ConfigDto>(yaml);
            return dto.ToDomain();
        }

        public async Task SaveConfigAsync(Config config)
        {
            var directory = Path.GetDirectoryName(_configPath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var dto = ConfigDto.FromDomain(config);
            var yaml = _serializer.Serialize(dto);
            await File.WriteAllTextAsync(_configPath, yaml);
        }

        public static bool IsFirstRun(Config config)
        {
            return string.IsNullOrWhiteSpace(config.Vault.Path);
        }

        private Config CreateDefaultConfig()
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return new Config(
                new VaultConfig(Path: string.Empty, DefaultVaultProviderId: string.Empty),
                new RuntimeConfig(
                    Path.Combine(home, ".local", "share", "agentdesk", "logs"),
                    Path.Combine(home, ".local", "share", "agentdesk", "sessions"),
                    "/bin/bash",
                    "nvim"
                ),
                new System.Collections.Generic.List<Provider>
                {
                    new("claude", "Claude", "claude", "claude"),
                    new("gemini", "Gemini", "gemini", "gemini"),
                    new("codex", "Codex", "codex", "codex"),
                    new("copilot", "GitHub Copilot", "gh", "gh copilot")
                },
                new System.Collections.Generic.List<Repo>(),
                new System.Collections.Generic.List<CredentialProfile>
                {
                    new("claude-work", "claude", "Claude Work", "work"),
                    new("gemini-personal", "gemini", "Gemini Personal", "personal")
                }
            );
        }
    }
}
