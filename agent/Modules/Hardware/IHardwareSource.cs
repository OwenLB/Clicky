using Clicky.Agent.Contracts;

namespace Clicky.Agent.Modules.Hardware;

/// <summary>Une source de mesures : LibreHardwareMonitor sous Windows, des valeurs simulées ailleurs.</summary>
public interface IHardwareSource : IDisposable
{
    string Name { get; }
    Hw Read();
}
