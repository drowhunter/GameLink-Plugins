using Microsoft.VisualBasic;

using PluginHelper;

using SharedLib;

using System.ComponentModel.Composition;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Numerics;
using System.Reflection;

using YawGLAPI;

using Quaternion = System.Numerics.Quaternion;

namespace GTSportPlugin
{
    [Export(typeof(Game))]
    [ExportMetadata("Name", "Gran Turismo Sport")]
    [ExportMetadata("Version", "1.0")]
    public class GTSportPlugin : Game
    {
        #region Standard Properties

        private IProfileManager controller;
        private IMainFormDispatcher dispatcher;


        private Stopwatch suspStopwatch = new Stopwatch();
        public int STEAM_ID => 0;

        public string PROCESS_NAME => "GTSport";

        public bool PATCH_AVAILABLE => false;

        public string AUTHOR => "Trevor Jones";

        public string Description => ResourceHelper.Description;
        public Stream Logo => ResourceHelper.Logo;
        public Stream SmallLogo => ResourceHelper.SmallLogo;
        public Stream Background => ResourceHelper.Background;

        public List<Profile_Component> DefaultProfile() => dispatcher.JsonToComponents(ResourceHelper.DefaultProfile);
        public LedEffect DefaultLED() => new LedEffect(EFFECT_TYPE.KNIGHT_RIDER, 0, [YawColor.WHITE], 0);
        public Dictionary<string, ParameterInfo[]> GetFeatures() => null;

        public Type GetConfigBody() => typeof(Config);

        private Config settings;

        #endregion

        private UDPListener listener;
        private RaceStateTracker raceState = new RaceStateTracker();

        public void Exit() => listener?.Stop();

        public string[] GetInputData() => InputHelper.GetValues<GTSportOutput>(default).Keys();

        

        public void Init()
        {
            this.settings = dispatcher.GetConfigObject<Config>();
            // Packet types 'B' and '~' were added in GT7 1.42, so only 'A' applies to this game.
            var packetType = SimInterfacePacketType.PacketType1;

            raceState = new RaceStateTracker();

            if (!IPAddress.TryParse(settings.IP, out var gameAddress))
                gameAddress = IPAddress.Broadcast;

            listener = new UDPListener(packetType, gameAddress, settings.Port);
            listener.OnPacketReceived += Listener_OnPacketReceived;
            suspStopwatch.Restart();
        }

        private void Listener_OnPacketReceived(object sender, byte[] buffer)
        {
            var sp = new SimulatorPacket();
            sp.Read(buffer);

            // The game keeps sending telemetry in menus, the post-race autopilot lap and the results
            // screen; only live driving may move the rig.
            bool wasActive = raceState.Active;
            if (raceState.Update(sp))
            {
                ReadFunction(sp);
            }
            else if (wasActive)
            {
                SendNeutral();
            }
        }

        /// <summary>Zero every input once when live driving ends, so the rig does not hold the last pose.</summary>
        private void SendNeutral()
        {
            foreach (var (i, key, value) in InputHelper.GetValues(new GTSportOutput()).WithIndex())
                controller.SetInput(i, value);
        }

        private void ReadFunction(SimulatorPacket sp)
        {
           
            var (pitch, yaw, roll) = sp.Rotation.ToPitchYawRoll();

            bool updateSusp = false;

            if (suspStopwatch.ElapsedMilliseconds > 100)
            {
                updateSusp = true;
                suspStopwatch.Restart();
            }

            var output = new GTSportOutput()
            {
                Yaw = yaw,
                Pitch = -pitch,
                Roll = roll,
                Sway = sp.Sway ?? 0f,
                Surge = -sp.Surge ?? 0f,
                Heave = sp.Heave ?? 0f,
                Kph = sp.MetersPerSecond * 3.6f,
                MaxKph = sp.CalculatedMaxSpeed * 3.6f,
                RPM = sp.EngineRPM,                
                OnTrack = sp.Flags.HasFlag(SimulatorFlags.CarOnTrack) ? 1 : 0,
                IsPaused = sp.Flags.HasFlag(SimulatorFlags.Paused) ? 1 : 0,
                Loading = sp.Flags.HasFlag(SimulatorFlags.LoadingOrProcessing) ? 1 : 0,
                InRace = 1, // only live driving reaches here; SendNeutral sets 0 when it ends
                CentripetalAcceleration = CalculateCentripetalAcceleration(Maths.WorldtoLocal(sp.Rotation, sp.Velocity), sp.AngularVelocity)
            };

            if (updateSusp)
            {
                output.TireFL_SusHeight = sp.TireFL_SusHeight;
                output.TireFR_SusHeight = sp.TireFR_SusHeight;
                output.TireRL_SusHeight = sp.TireRL_SusHeight;
                output.TireRR_SusHeight = sp.TireRR_SusHeight;
            }

            
            foreach (var (i, key, value) in InputHelper.GetValues(output).WithIndex())
                controller.SetInput(i, value);

        }

        public void PatchGame()
        {
        }

        public void SetReferences(IProfileManager controller, IMainFormDispatcher dispatcher)
        {
            this.controller = controller;
            this.dispatcher = dispatcher;
        }


        public float CalculateCentripetalAcceleration(Vector3 velocity, Vector3 angularVelocity)
        {
            var Fc = velocity.Length() * angularVelocity.Length();

            return Fc * (angularVelocity.Y >= 0 ? -1 : 1);

        }

       
    }
}
