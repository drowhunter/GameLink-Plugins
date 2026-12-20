using System;

namespace GT6Plugin
{
    /// <summary>
    /// Decrypts packets from Gran Turismo 6's Simulator Interface.
    /// </summary>
    /// <remarks>
    /// TODO(GT6): PLACEHOLDER. This was cloned from GT7Plugin and the Gran Turismo 6 decryption has not been
    /// written yet: fill in the key/IV handling for Gran Turismo 6. Until then every packet is rejected
    /// (UDPListener catches the exception and drops the packet).
    /// </remarks>
    public class SimulatorInterfaceCryptorGT6
    {
        public SimulatorInterfaceCryptorGT6(SimInterfacePacketType packetType)
        {
        }

        public void Decrypt(Span<byte> bytes)
        {
            throw new NotImplementedException("TODO(GT6): Gran Turismo 6 Simulator Interface decryption is not implemented yet.");
        }
    }
}
