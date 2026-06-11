using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Runboard.Core.Interfaces;
using Runboard.Core.Models;

namespace Runboard.Infrastructure.Vault
{
    public class VaultService : IVaultService
    {
        private readonly VaultConfig _config;
        private readonly RuntimeConfig _runtime;

        public VaultService(VaultConfig config, RuntimeConfig runtime)
        {
            _config = config;
            _runtime = runtime;
        }

        public async Task<string> CreateTaskPacketAsync(string templateName, Dictionary<string, string> values)
        {
            var templatePath = Path.Combine(_config.Path, "VAULT-META", "Templates", $"{templateName}.md");
            if (!File.Exists(templatePath))
            {
                await EnsureDefaultTaskPacketTemplateAsync(templatePath);
            }

            var content = await File.ReadAllTextAsync(templatePath);
            foreach (var (key, value) in values)
            {
                content = content.Replace($"{{{{{key}}}}}", value);
            }

            if (!content.StartsWith("[[", StringComparison.Ordinal))
            {
                var parent = values.TryGetValue("ParentNote", out var parentNote)
                    ? parentNote
                    : "HOME";
                content = $"[[{parent}]]\n\n{content}";
            }

            // Determine target path from values or use a default
            if (!values.TryGetValue("TargetPath", out var targetPath))
            {
                var okr = values.TryGetValue("OKR", out var okrValue) ? okrValue : "General";
                var project = values.TryGetValue("Project", out var projectValue) ? projectValue : "Project";
                var task = values.TryGetValue("Task", out var taskValue) ? taskValue : $"Task-{DateTime.Now:yyyyMMdd-HHmm}";
                targetPath = Path.Combine(
                    _config.Path,
                    "WORK",
                    "OKRs",
                    SanitizePathSegment(okr),
                    SanitizePathSegment(project),
                    "PLANNING",
                    SanitizePathSegment(task),
                    "IMPLEMENTATION-PLAN.md");
            }
            else
            {
                targetPath = Path.Combine(_config.Path, targetPath);
            }

            var directory = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            await File.WriteAllTextAsync(targetPath, content);
            return targetPath;
        }

        public Task<IEnumerable<string>> GetTemplatesAsync()
        {
            var templateDir = Path.Combine(_config.Path, "VAULT-META", "Templates");
            if (!Directory.Exists(templateDir))
            {
                return Task.FromResult(Enumerable.Empty<string>());
            }

            var templates = Directory.GetFiles(templateDir, "*.md")
                .Select(Path.GetFileNameWithoutExtension)
                .Where(n => n != null)
                .Select(n => n!);

            return Task.FromResult(templates);
        }

        public async Task<string> WriteSessionNoteAsync(Session session, string content)
        {
            var noteDir = Path.Combine(_config.Path, _config.SessionNotesPath);
            if (!Directory.Exists(noteDir))
            {
                Directory.CreateDirectory(noteDir);
            }

            var safeSession = SanitizePathSegment(session.Name);
            var notePath = Path.Combine(noteDir, $"{DateTime.Now:yyyy-MM-dd-HHmm}-{safeSession}.md");
            var backlink = Path.GetFileNameWithoutExtension(_config.MemoryIndexPath);
            var noteContent = $@"[[{backlink}]]

# Session Note: {session.Name}
Date: {DateTime.Now}
Session ID: {session.Id}
Repo: {session.RepoId}

## Content
{content}
";
            await File.WriteAllTextAsync(notePath, noteContent);
            return notePath;
        }

        public Task<IReadOnlyList<VaultEntry>> ListAsync(string relativeFolder)
        {
            var full = Path.Combine(_config.Path, relativeFolder.Replace('/', Path.DirectorySeparatorChar));
            if (!Directory.Exists(full))
            {
                return Task.FromResult<IReadOnlyList<VaultEntry>>(Array.Empty<VaultEntry>());
            }

            var directories = Directory
                .GetDirectories(full)
                .Select(d => new VaultEntry(
                    Path.GetRelativePath(_config.Path, d),
                    true,
                    Directory.GetLastWriteTimeUtc(d)));

            var files = Directory
                .GetFiles(full)
                .Select(f => new VaultEntry(
                    Path.GetRelativePath(_config.Path, f),
                    false,
                    File.GetLastWriteTimeUtc(f)));

            return Task.FromResult<IReadOnlyList<VaultEntry>>(directories
                .Concat(files)
                .OrderByDescending(e => e.LastModifiedUtc)
                .ToList());
        }

        public Task OpenInEditorAsync(string path)
        {
            var fullPath = Path.IsPathRooted(path)
                ? path
                : Path.Combine(_config.Path, path);

            var startInfo = new ProcessStartInfo
            {
                FileName = _runtime.Editor,
                RedirectStandardOutput = false,
                RedirectStandardError = false,
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = _config.Path
            };
            startInfo.ArgumentList.Add(fullPath);

            var process = Process.Start(startInfo);
            if (process == null)
            {
                throw new InvalidOperationException($"Unable to start editor '{_runtime.Editor}'.");
            }

            return Task.CompletedTask;
        }

        private static async Task EnsureDefaultTaskPacketTemplateAsync(string templatePath)
        {
            var directory = Path.GetDirectoryName(templatePath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var defaultTemplate = @"[[{{ParentNote}}]]

# {{Task}}

## Goal
{{Goal}}

## Source Plan
{{SourcePlan}}

## Target Repo
{{TargetRepo}}

## Target Branch
{{TargetBranch}}

## Agent Assignment
{{AgentAssignment}}

## Constraints
{{Constraints}}

## Required Validation
{{RequiredValidation}}

## Expected Output
{{ExpectedOutput}}

## Risks
{{Risks}}

## Reconcile Instructions
{{ReconcileInstructions}}
";

            await File.WriteAllTextAsync(templatePath, defaultTemplate);
        }

        private static string SanitizePathSegment(string value)
        {
            var invalid = Path.GetInvalidFileNameChars();
            var result = new string(value.Select(ch => invalid.Contains(ch) ? '-' : ch).ToArray()).Trim();
            return string.IsNullOrWhiteSpace(result) ? "item" : result;
        }
    }
}
