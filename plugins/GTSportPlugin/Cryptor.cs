using System;

namespace GTSportPlugin
{
    /// <summary>
    /// Decrypts packets from Gran Turismo Sport's Simulator Interface.
    /// </summary>
    /// <remarks>
    /// TODO(GTSport): PLACEHOLDER. This was cloned from GT7Plugin and the Gran Turismo Sport decryption has not been
    /// written yet: fill in the key/IV handling for Gran Turismo Sport. Until then every packet is rejected
    /// (UDPListener catches the exception and drops the packet).
    /// </remarks>
    public class SimulatorInterfaceCryptorGTSport
    {
        public SimulatorInterfaceCryptorGTSport(SimInterfacePacketType packetType)
        {
        }

        public void Decrypt(Span<byte> bytes)
        {
            throw new NotImplementedException("TODO(GTSport): Gran Turismo Sport Simulator Interface decryption is not implemented yet.");
        }
    }
}
