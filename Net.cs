using Bolt;
using SonsSdk.Networking;
using UdpKit;

namespace WrightFlyer;

// The host owns every flyer: that it exists, who sits where, its batteries, upgrades and damage. Whoever sits at the
// controls flies it on their own machine and sends where it is many times a second; the host passes it on.
// Alone, none of this is sent.
public class Net : Packets.NetEvent
{
    public enum Kind : byte { Board = 1, Leave, Charge, Upgrade, Repair, Hurt }
    public const int RackUp = 1, MotorUp = 2, WheelsUp = 3;
    const byte HelloMsg = 1, StateMsg = 2, PoseMsg = 3, AskMsg = 4, GoneMsg = 6, BuiltMsg = 7;

    public static readonly Net Event = new();
    public override string Id => "WrightFlyer_Net";

    static GlobalTargets Out => Core.Client ? GlobalTargets.OnlyServer : GlobalTargets.Others;

    public static void Hello()
    {
        if (!Core.Client) return;
        var p = Event.NewPacket(1, GlobalTargets.OnlyServer);
        p.Packet.WriteByte(HelloMsg);
        Event.Send(p);
    }

    static void V3(UdpPacket p, Vector3 v) { p.WriteFloat(v.x); p.WriteFloat(v.y); p.WriteFloat(v.z); }
    static Vector3 V3(UdpPacket p) => new(p.ReadFloat(), p.ReadFloat(), p.ReadFloat());
    static void Q(UdpPacket p, Quaternion q) { p.WriteFloat(q.x); p.WriteFloat(q.y); p.WriteFloat(q.z); p.WriteFloat(q.w); }
    static Quaternion Q(UdpPacket p) => new(p.ReadFloat(), p.ReadFloat(), p.ReadFloat(), p.ReadFloat());

    // Host: everything about one flyer.
    public static void State(Plane f)
    {
        if (!Core.Online || Core.Client) return;
        var p = Event.NewPacket(96, GlobalTargets.Others);
        p.Packet.WriteByte(StateMsg);
        p.Packet.WriteInt(f.Id);
        V3(p.Packet, f.Pos);
        Q(p.Packet, f.Rot);
        p.Packet.WriteFloat(f.Charge);
        p.Packet.WriteFloat(f.Hp);
        p.Packet.WriteByte((byte)(f.Rack | f.Motors << 2 | (f.Wheels ? 16 : 0)));
        foreach (var s in f.Spots) p.Packet.WriteULong(s);
        Event.Send(p);
    }

    public static void Gone(Plane f)
    {
        if (!Core.Online || Core.Client) return;
        var p = Event.NewPacket(8, GlobalTargets.Others);
        p.Packet.WriteByte(GoneMsg);
        p.Packet.WriteInt(f.Id);
        Event.Send(p);
    }

    // The machine that flies it: where it is, how it moves, the throttle and the batteries.
    public static void Pose(Plane f)
    {
        if (!Core.Online) return;
        var p = Event.NewPacket(72, Out);
        WritePose(p.Packet, f.Id, f.Pos, f.Vel, f.Rot, f.Throttle, f.Charge, (byte)(f.Grounded ? 1 : 0));
        Event.Send(p);
    }

    static void WritePose(UdpPacket p, int id, Vector3 pos, Vector3 vel, Quaternion rot, float throttle, float charge, byte flags)
    {
        p.WriteByte(PoseMsg);
        p.WriteInt(id);
        V3(p, pos);
        V3(p, vel);
        Q(p, rot);
        p.WriteFloat(throttle);
        p.WriteFloat(charge);
        p.WriteByte(flags);
    }

    // Something a player does to a flyer: done at once by the host (or alone), asked of the host by a client.
    public static void Act(Plane f, Kind kind, int arg = 0)
    {
        if (!Core.Client)
        {
            if (Fleet.Do(f, kind, arg, Core.Me)) State(f);
            return;
        }
        var p = Event.NewPacket(24, GlobalTargets.OnlyServer);
        p.Packet.WriteByte(AskMsg);
        p.Packet.WriteInt(f.Id);
        p.Packet.WriteByte((byte)kind);
        p.Packet.WriteInt(arg);
        p.Packet.WriteULong(Core.Me);
        Event.Send(p);
    }

    // A client finished a flyer blueprint: the host makes the flyer.
    public static void Built(Vector3 pos, float yaw)
    {
        var p = Event.NewPacket(20, GlobalTargets.OnlyServer);
        p.Packet.WriteByte(BuiltMsg);
        V3(p.Packet, pos);
        p.Packet.WriteFloat(yaw);
        Event.Send(p);
    }

    public static void Board(Plane f, int spot) => Act(f, Kind.Board, spot);
    public static void Leave(Plane f) => Act(f, Kind.Leave);
    public static void Hurt(Plane f, int hp) => Act(f, Kind.Hurt, hp);

    public override void Read(UdpPacket packet, BoltConnection from)
    {
        if (!Core.InGame) return;
        try { Handle(packet); }
        catch (Exception e) { Core.Err(e); }
    }

    static void Handle(UdpPacket packet)
    {
        var msg = packet.ReadByte();
        switch (msg)
        {
            case HelloMsg:
                if (Core.Client) return;
                foreach (var f in Fleet.All) State(f);
                break;
            case GoneMsg:
                Fleet.Remove(Fleet.Find(packet.ReadInt()));
                break;
            case StateMsg:
            {
                var id = packet.ReadInt();
                var at = V3(packet);
                var rot = Q(packet);
                var f = Fleet.Find(id) ?? Fleet.Spawn(id, at, rot.eulerAngles.y, false);
                if (f == null) return;
                var charge = packet.ReadFloat();
                f.Hp = packet.ReadFloat();
                var flags = packet.ReadByte();
                f.Rack = flags & 3;
                f.Motors = Mathf.Clamp(flags >> 2 & 3, 1, 2);
                f.Wheels = (flags & 16) != 0;
                // (The batteries drain where it flies: the host's word counts only when a battery is added.)
                if (!f.Mine || charge > f.Charge + 0.5f || f.HeardAt < 0) f.Charge = charge;
                if (f.HeardAt < 0) { f.Pos = f.HeardPos = at; f.Rot = f.HeardRot = rot; f.HeardAt = Time.time; }
                for (var i = 0; i < f.Spots.Length; i++) f.Spots[i] = packet.ReadULong();
                Fleet.Seated(f);
                break;
            }
            case PoseMsg:
            {
                var id = packet.ReadInt();
                var f = Fleet.Find(id);
                var pos = V3(packet);
                var vel = V3(packet);
                var rot = Q(packet);
                var throttle = packet.ReadFloat();
                var charge = packet.ReadFloat();
                var flags = packet.ReadByte();
                if (f == null || f.Mine) return;
                f.HeardPos = pos;
                f.HeardVel = vel;
                f.HeardRot = rot;
                f.HeardAt = Time.time;
                f.Throttle = throttle;
                f.Charge = charge;
                var grounded = (flags & 1) != 0;
                if (grounded && !f.Grounded && vel.y < -1) Fx.Thump(f, -vel.y);
                f.Grounded = grounded;
                if (!Core.Client)
                {
                    // (Relayed as heard, not as smoothed here.)
                    var p = Event.NewPacket(72, GlobalTargets.Others);
                    WritePose(p.Packet, id, pos, vel, rot, throttle, charge, flags);
                    Event.Send(p);
                }
                break;
            }
            case BuiltMsg:
            {
                if (Core.Client) return;
                var pos = V3(packet);
                var yaw = packet.ReadFloat();
                Blueprint.Finish(pos, yaw);
                break;
            }
            case AskMsg:
            {
                if (Core.Client) return;
                var f = Fleet.Find(packet.ReadInt());
                var kind = (Kind)packet.ReadByte();
                var arg = packet.ReadInt();
                var who = packet.ReadULong();
                if (f != null && Fleet.Do(f, kind, arg, who)) State(f);
                break;
            }
        }
    }
}
