// Copyright (c) Charlie Poole, Rob Prouse and Contributors. MIT License - see LICENSE.txt

using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using NUnit.Common;
using NUnit.Engine.Extensibility;
using NUnit.Extensibility;

namespace NUnit.Engine.Agents
{
    [Extension(Description = "Pluggable agent running tests under .NET 4.6.2", ExtensibilityVersion = "4.0.0")]
    [ExtensionProperty("AgentType", "LocalProcess")]
    [ExtensionProperty("TargetFramework", ".NETFramework,Version=v4.6.2")]
    public class Net462AgentLauncher : IAgentLauncher
    {
        private static readonly string LAUNCHER_DIR = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? string.Empty;
        private static readonly string AGENT_DIR = GetAgentDirectory();
        private static readonly string AGENT_PATH = Path.Combine(AGENT_DIR, "nunit-agent-net462.exe");
        private static readonly string X86_AGENT_PATH = Path.Combine(AGENT_DIR, "nunit-agent-net462-x86.exe");

        // Framework startup can fail before Main if the executable's potential
        // .config path reaches MAX_PATH, including on long-path-aware Windows.
        private const int MAX_FRAMEWORK_EXECUTABLE_PATH = 252;

        // Agent Core is loaded using the original directory. Its DLL path must
        // be shorter than MAX_PATH, even when the executable uses a short name.
        private const int MAX_FRAMEWORK_AGENT_DIRECTORY_PATH = 238;

        private const string RUNTIME_IDENTIFIER = ".NETFramework";
        private static readonly Version RUNTIME_VERSION = new Version(4, 6, 2);
        private static readonly FrameworkName TARGET_FRAMEWORK = new FrameworkName(RUNTIME_IDENTIFIER, RUNTIME_VERSION);

        /// <summary>
        /// Gets the sibling agent directory without passing device-path syntax or
        /// unresolved parent segments to the Framework executable's startup path.
        /// </summary>
        private static string GetAgentDirectory()
        {
            string? directory = Path.GetDirectoryName(LAUNCHER_DIR);
            if (directory is not null)
            {
                return Path.Combine(RemoveDevicePrefix(directory), "agent");
            }
            return "agent";
        }

        private static string RemoveDevicePrefix(string path)
        {
            if (path.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase))
                return path.Remove(2, 6); // Preserve the leading UNC separator pair.
            if (path.StartsWith(@"\\?\", StringComparison.Ordinal)
                && path.Length > 5 && path[5] == ':')
                return path.Substring(4);
            return path;
        }

        /// <summary>
        /// Returns a Framework-compatible executable path on Windows. Existing
        /// short names may allow launch without moving or copying the agent.
        /// </summary>
        private static string GetLaunchPath(string path)
        {
            if (!Platform.IsWindows)
                return path;

            string directory = Path.GetDirectoryName(path) ?? string.Empty;
            if (directory.Length > MAX_FRAMEWORK_AGENT_DIRECTORY_PATH)
                throw new NUnitEngineException(
                    $"The .NET Framework agent directory path is too long ({directory.Length} characters): {directory}. "
                    + "The agent must be able to load nunit.agent.core.dll from this directory. "
                    + "Install NUnit or its .NET Framework agent in a shorter directory. "
                    + $"The agent directory path must be at most {MAX_FRAMEWORK_AGENT_DIRECTORY_PATH} characters on Windows.");

            if (path.Length <= MAX_FRAMEWORK_EXECUTABLE_PATH)
                return path;

            string extendedPath = path.StartsWith(@"\\", StringComparison.Ordinal)
                ? path.Insert(2, @"?\UNC\")
                : @"\\?\" + path;
            var buffer = new StringBuilder(260);
            uint length = GetShortPathName(extendedPath, buffer, (uint)buffer.Capacity);
            if (length > 0 && length < buffer.Capacity)
            {
                string shortPath = RemoveDevicePrefix(buffer.ToString());
                // On long installations, shortening only the directory can allow
                // Framework startup but leave the agent unable to register.
                if (shortPath.Length <= MAX_FRAMEWORK_EXECUTABLE_PATH
                    && !string.Equals(Path.GetFileName(shortPath), Path.GetFileName(path), StringComparison.OrdinalIgnoreCase))
                    return shortPath;
            }

            throw new NUnitEngineException(
                $"The .NET Framework agent executable path is too long ({path.Length} characters): {path}. "
                + "Install NUnit or its .NET Framework agent in a shorter directory. "
                + $"The executable path must be at most {MAX_FRAMEWORK_EXECUTABLE_PATH} characters on Windows.");
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetShortPathName(string longPath, StringBuilder shortPath, uint bufferLength);

        public TestAgentInfo AgentInfo => new TestAgentInfo(
            GetType().Name,
            TestAgentType.LocalProcess,
            TARGET_FRAMEWORK);

        public bool CanCreateAgent(TestPackage package)
        {
            // Get target runtime from package
            string runtimeSetting = package.Settings.GetValueOrDefault(SettingDefinitions.TargetFrameworkName);
            var targetRuntime = new FrameworkName(runtimeSetting);

            return targetRuntime.Identifier == RUNTIME_IDENTIFIER && targetRuntime.Version.Major <= RUNTIME_VERSION.Major;
        }

        public Process CreateAgent(Guid agentId, string agencyUrl, TestPackage package)
        {
            // Should not be called unless we have previously checked CanCreateAgent
            if (!CanCreateAgent(package))
                throw new ArgumentException("Unable to create agent. Check result of CanCreateAgent before calling CreateAgent.", nameof(package));

            var process = new Process()
            {
                EnableRaisingEvents = true
            };

            // Access package settings
            var settings = package.Settings;
            bool runAsX86 = settings.GetValueOrDefault(SettingDefinitions.RunAsX86);
            bool debugTests = settings.GetValueOrDefault(SettingDefinitions.DebugTests);
            bool debugAgent = settings.GetValueOrDefault(SettingDefinitions.DebugAgent);
            string traceLevel = settings.GetValueOrDefault(SettingDefinitions.InternalTraceLevel) ?? "Warning";
            bool loadUserProfile = settings.GetValueOrDefault(SettingDefinitions.LoadUserProfile);
            string workDirectory = settings.GetValueOrDefault(SettingDefinitions.WorkDirectory);

#if NETFRAMEWORK
            var sb = new StringBuilder($"--agentId={agentId} --agencyUrl={agencyUrl} --pid={Process.GetCurrentProcess().Id}");
#else
            var sb = new StringBuilder($"--agentId={agentId} --agencyUrl={agencyUrl} --pid={Environment.ProcessId}");
#endif

            // Set options that need to be in effect before the package
            // is loaded by using the command line.
            sb.Append(" --trace=").EscapeProcessArgument(traceLevel);
            if (debugAgent)
                sb.Append(" --debug-agent");
            if (debugTests)
                sb.Append(" --debug-tests");
            if (workDirectory != string.Empty)
                sb.Append(" --work=").EscapeProcessArgument(workDirectory);

            string arguments = sb.ToString();

            var startInfo = process.StartInfo;
            startInfo.UseShellExecute = false;
            startInfo.CreateNoWindow = true;
            startInfo.WorkingDirectory = Environment.CurrentDirectory;
            if (Platform.IsWindows)
                startInfo.LoadUserProfile = loadUserProfile;

            startInfo.FileName = GetLaunchPath(runAsX86 ? X86_AGENT_PATH : AGENT_PATH);
            startInfo.Arguments = arguments;

            return process;
        }
    }
}
