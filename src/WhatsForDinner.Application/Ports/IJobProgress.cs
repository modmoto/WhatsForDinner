namespace WhatsForDinner.Application.Ports;

/// <summary>Tells whoever watches a running job how far it is.</summary>
public interface IJobProgress
{
    void Report(string what, int done, int total);
}
