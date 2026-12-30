// Load the recipe
#load nuget:?package=NUnit.Cake.Recipe&version=2.0.0-beta.8
// Comment out above line and uncomment below for local tests of recipe changes
//#load ../NUnit.Cake.Recipe/recipe/*.cake

BuildSettings.Initialize
(
    context: Context,
    title: "Net462PluggableAgent",
    solutionFile: "net462-pluggable-agent.slnx",
    unitTests: "**/*.tests.exe",
    githubOwner: "NUnit",
    githubRepository: "net462-pluggable-agent",
    exemptFiles: new[] { "ProcessUtils.cs" }
);

var PackageTests = new PackageTest[]
{
    new PackageTest(1, "Net462PackageTest")
    {
        Description = "Run mock-assembly.dll targeting .NET 4.6.2",
        Arguments = "testdata/net462/mock-assembly.dll",
        ExpectedResult = new ExpectedResult("Failed")
        {
            Total = 35, Passed = 21, Failed = 5, Warnings = 1, Inconclusive = 1, Skipped = 7,
            Assemblies = new ExpectedAssemblyResult[] { new ExpectedAssemblyResult("mock-assembly.dll") }
        }
    },
    new PackageTest(1, "Net462X86PackageTest")
    {
        Description = "Run mock-assembly-x86.dll targeting .NET 4.6.2",
        Arguments = "testdata/net462/mock-assembly-x86.dll",
        ExpectedResult = new ExpectedResult("Failed")
        {
            Total = 35, Passed = 21, Failed = 5, Warnings = 1, Inconclusive = 1, Skipped = 7,
            Assemblies = new ExpectedAssemblyResult[] { new ExpectedAssemblyResult("mock-assembly-x86.dll") }
        }
    },
    new PackageTest(1, "Net462WindowsFormsTest")
    {
        Description = "Run test using windows forms under .NET 4.6.2",
        Arguments = "testdata/net462/windows-test.dll",
        ExpectedResult = new ExpectedResult("Passed")
        {
            Total = 2, Passed = 2, Failed = 0, Warnings = 0, Inconclusive = 0, Skipped = 0,
            Assemblies = new ExpectedAssemblyResult[] { new ExpectedAssemblyResult("windows-test.dll") }
        }
    },
    // Without the agent's config file, the agent ends and there are no results
    new PackageTest(1, "Net462BackgroundExceptionTest")
    {
        Description = "Run test that throws on a background thread under .NET 4.6.2",
        Arguments = "testdata/net462/background-exception-test.dll",
        ExpectedResult = new ExpectedResult("Failed")
        {
            Total = 2, Passed = 1, Failed = 1, Warnings = 0, Inconclusive = 0, Skipped = 0,
            Assemblies = new ExpectedAssemblyResult[] { new ExpectedAssemblyResult("background-exception-test.dll") }
        }
    }
};

BuildSettings.Packages.Add(new NuGetPackage(
    id: "NUnit.Extension.Net462PluggableAgent",
    source: BuildSettings.NuGetDirectory + "Net462PluggableAgent.nuspec",
    basePath: BuildSettings.OutputDirectory,
    checks: new PackageCheck[]
    {
        HasFiles("LICENSE.txt", "README.md", "nunit_256.png"),
        HasDirectory("tools/agent").WithFiles(
            "nunit-agent-net462.addins", "nunit-agent-net462.exe", "nunit-agent-net462.exe.config",
            "nunit-agent-net462-x86.exe", "nunit-agent-net462-x86.exe.config",
            "nunit.engine.api.dll", "nunit.common.dll",
            "nunit.extensibility.api.dll", "nunit.extensibility.dll", "nunit.agent.core.dll", "TestCentric.Metadata.dll"),
        HasDirectory("tools/net462").WithFiles(
            "nunit-agent-launcher-net462.addins", "nunit-agent-launcher-net462.dll", "nunit.engine.api.dll"),
        HasDirectory("tools/net10.0").WithFiles(
            "nunit-agent-launcher-net462.addins", "nunit-agent-launcher-net462.dll", "nunit.engine.api.dll")
    },
    //symbols: new PackageCheck[]
    testRunner: new AgentRunner(
        BuildSettings.NuGetTestDirectory + "NUnit.Extension.Net462PluggableAgent." + BuildSettings.PackageVersion + "/tools/agent/nunit-agent-net462.exe"),
    tests: PackageTests
    ));

// Like the NuGet package, CI pushes the Chocolatey package to MyGet, and only
// beta.N and full releases publish it to chocolatey.org.
var ChocolateyAgentPackage = new ChocolateyPackage(
    "nunit-extension-net462-pluggable-agent",
    source: BuildSettings.ChocolateyDirectory + "net462-pluggable-agent.nuspec",
    checks: new PackageCheck[]
    {
        HasDirectory("tools").WithFiles(
            "LICENSE.txt", "README.md", "nunit_256.png", "VERIFICATION.txt"),
        HasDirectory("tools/agent").WithFiles(
            "nunit-agent-net462.addins", "nunit-agent-net462.exe", "nunit-agent-net462.exe.config",
            "nunit-agent-net462-x86.exe", "nunit-agent-net462-x86.exe.config",
            "nunit.engine.api.dll", "nunit.common.dll",
            "nunit.extensibility.api.dll", "nunit.extensibility.dll", "nunit.agent.core.dll", "TestCentric.Metadata.dll"),
        HasDirectory("tools/net462").WithFiles(
            "nunit-agent-launcher-net462.addins", "nunit-agent-launcher-net462.dll", "nunit.engine.api.dll"),
        HasDirectory("tools/net10.0").WithFiles(
            "nunit-agent-launcher-net462.addins", "nunit-agent-launcher-net462.dll", "nunit.engine.api.dll")
    },
    testRunner: new AgentRunner(
        BuildSettings.ChocolateyTestDirectory + "nunit-extension-net462-pluggable-agent." + BuildSettings.ChocolateyPackageVersion + "/tools/agent/nunit-agent-net462.exe"),
    tests: PackageTests);

BuildSettings.Packages.Add(ChocolateyAgentPackage);

//////////////////////////////////////////////////////////////////////
// EXECUTION
//////////////////////////////////////////////////////////////////////

Build.Run();
