namespace WhatsForDinner.Application.Ports;

/// <summary>Secret that signs file links.</summary>
public interface ILinkKey
{
    byte[] Read();
}
