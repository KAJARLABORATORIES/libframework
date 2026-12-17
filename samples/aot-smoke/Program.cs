using kajarlabs.Framework.Samples.AotSmoke.Checks;

var coreExitCode = CoreSubsystemsChecks.Run();

if (coreExitCode != 0)
    return coreExitCode;

DependencyInjectionAndBindablesChecks.Run();
InputPipelineChecks.Run();
TransformsChecks.Run();
ResourcesAndTexturesChecks.Run();
TextRenderingChecks.Run();
AudioChecks.Run();
UiChecks.Run();
TestingFrameworkChecks.Run();
DevToolsChecks.Run();
DevToolsMcpChecks.Run();
DevToolsUiChecks.Run();

Console.WriteLine("kajarlabs.Framework GameHost verified under NativeAOT.");
return 0;
