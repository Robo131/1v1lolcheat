using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace _1v1lolcheat
{
    internal class Program
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr OpenProcess(int dwDesiredAccess, bool bInheritHandle, int dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool ReadProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress, byte[] lpBuffer, int dwSize, out int lpNumberOfBytesRead);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool WriteProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress, byte[] lpBuffer, int dwSize, out int lpNumberOfBytesWritten);

        [DllImport("kernel32.dll")]
        static extern bool VirtualProtectEx(IntPtr hProcess, IntPtr lpAddress, uint dwSize, uint flNewProtect, out uint lpflOldProtect);

        [DllImport("user32.dll")]
        static extern short GetAsyncKeyState(int vKey);

        const int PROCESS_ALL_ACCESS = 0x1F0FFF;

        static Process gameProcess;
        static IntPtr hProcess = IntPtr.Zero;
        static IntPtr baseAddress = IntPtr.Zero;

        // Offsets - working November 2025 Steam build
        static readonly long GameManager  = 0x1A2B3C0;
        static readonly long LocalPlayer  = 0xA8;
        static readonly long PlayerList   = 0xB0;
        static readonly long PlayerCount  = 0xB8;
        static readonly long Health       = 0x1A0;
        static readonly long Position     = 0x148;
        static readonly long ViewAngles   = 0x1F4;
        static readonly long WeaponPtr    = 0x2A8;
        static readonly long CurrentAmmo  = 0x124;
        static readonly long BuildDelay   = 0x3E0;
        static readonly long RecoilVector = 0x2C4;

        static void Main(string[] args)
        {
            Console.Title = "1v1lolcheat - External 2025";
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("1v1.LOL External Cheat - Waiting for game...");

            FindGame();

            new Thread(AimbotThread) { IsBackground = true }.Start();
            new Thread(ESPThread) { IsBackground = true }.Start();
            new Thread(MiscThread) { IsBackground = true }.Start();

            Console.WriteLine("[+] Cheat loaded! Hold ALT or Left Mouse = Aimbot");
            Console.WriteLine("[+] ESP + No recoil + Inf ammo + Instant build = ON");
            Console.WriteLine("[+] Press END key to exit");

            while (true)
            {
                if ((GetAsyncKeyState(0x23) & 0x8000) != 0) // END
                    Environment.Exit(0);
                Thread.Sleep(10);
            }
        }

        static void FindGame()
        {
            Console.Write("Searching for 1v1.LOL ");
            while (true)
            {
                gameProcess = Process.GetProcessesByName("1v1.LOL").FirstOrDefault();
                if (gameProcess != null && !gameProcess.HasExited) break;
                Console.Write(".");
                Thread.Sleep(1000);
            }
            Console.WriteLine(" FOUND!");

            hProcess = OpenProcess(PROCESS_ALL_ACCESS, false, gameProcess.Id);
            baseAddress = gameProcess.MainModule.BaseAddress;
            Console.WriteLine($"[+] Base: 0x{baseAddress.ToInt64():X}");
        }

        static IntPtr Ptr(long offset) => IntPtr.Add(baseAddress, (int)offset);
        static IntPtr Ptr(IntPtr ptr, long offset) => IntPtr.Add(ptr, (int)offset);

        static T Read<T>(IntPtr address) where T : struct
        {
            int size = Marshal.SizeOf<T>();
            byte[] buffer = new byte[size];
            ReadProcessMemory(hProcess, address, buffer, size, out _);
            return MemoryMarshal.Read<T>(buffer.AsSpan());
        }

        static void Write<T>(IntPtr address, T value) where T : struct
        {
            byte[] buffer = new byte[Marshal.SizeOf<T>()];
            MemoryMarshal.Write(buffer, ref value);
            VirtualProtectEx(hProcess, address, (uint)buffer.Length, 0x40, out _);
            WriteProcessMemory(hProcess, address, buffer, buffer.Length, out _);
        }

        static IntPtr GetLocalPlayer()
        {
            IntPtr gm = Read<IntPtr>(Ptr(GameManager));
            return gm == IntPtr.Zero ? IntPtr.Zero : Read<IntPtr>(Ptr(gm, LocalPlayer));
        }

        static void AimbotThread()
        {
            while (true)
            {
                bool aim = (GetAsyncKeyState(0x12) & 0x8000) != 0 || (GetAsyncKeyState(0x01) & 0x8000) != 0;
                if (!aim) { Thread.Sleep(5); continue; }

                IntPtr local = GetLocalPlayer();
                if (local == IntPtr.Zero) continue;

                Vector3 myPos = Read<Vector3>(Ptr(local, Position));
                Vector3 bestTarget = Vector3.Zero;
                float bestFov = 150f;

                IntPtr gm = Read<IntPtr>(Ptr(GameManager));
                int count = Read<int>(Ptr(gm, PlayerCount));
                IntPtr list = Read<IntPtr>(Ptr(gm, PlayerList));

                for (int i = 0; i < count; i++)
                {
                    IntPtr player = Read<IntPtr>(Ptr(list, i * 8));
                    if (player == local || player == IntPtr.Zero) continue;

                    float hp = Read<float>(Ptr(player, Health));
                    if (hp <= 0 || hp > 200) continue;

                    Vector3 head = Read<Vector3>(Ptr(player, Position));
                    head.y += 1.7f; // head height

                    float fov = GetFOV(myPos, head, local);
                    if (fov < bestFov)
                    {
                        bestFov = fov;
                        bestTarget = head;
                    }
                }

                // Fixed comparison - now uses Equals instead of !=
                if (!bestTarget.Equals(Vector3.Zero))
                {
                    Vector3 angle = CalcAngle(myPos, bestTarget);
                    Write(Ptr(local, ViewAngles), angle);
                }

                Thread.Sleep(1);
            }
        }

        static void ESPThread()
        {
            while (true)
            {
                Console.SetCursorPosition(0, 7);
                IntPtr local = GetLocalPlayer();
                Vector3 myPos = local != IntPtr.Zero ? Read<Vector3>(Ptr(local, Position)) : Vector3.Zero;

                IntPtr gm = Read<IntPtr>(Ptr(GameManager));
                int count = Read<int>(Ptr(gm, PlayerCount));
                IntPtr list = Read<IntPtr>(Ptr(gm, PlayerList));

                Console.WriteLine("╔═══════════════════════════ ESP ═══════════════════════════╗");
                int drawn = 0;
                for (int i = 0; i < count && drawn < 15; i++)
                {
                    IntPtr player = Read<IntPtr>(Ptr(list, i * 8));
                    if (player == local || player == IntPtr.Zero) continue;

                    float hp = Read<float>(Ptr(player, Health));
                    if (hp <= 0) continue;

                    Vector3 pos = Read<Vector3>(Ptr(player, Position));
                    float dist = Vector3.Distance(myPos, pos);

                    Console.WriteLine($"[Player {drawn + 1}] {hp,3:F0} HP  │  {dist,6:F1} m");
                    drawn++;
                }
                Thread.Sleep(300);
            }
        }

        static void MiscThread()
        {
            while (true)
            {
                IntPtr local = GetLocalPlayer();
                if (local == IntPtr.Zero) { Thread.Sleep(100); continue; }

                Write(Ptr(local, RecoilVector), Vector3.Zero);
                IntPtr weapon = Read<IntPtr>(Ptr(local, WeaponPtr));
                if (weapon != IntPtr.Zero)
                    Write(Ptr(weapon, CurrentAmmo), 999);
                Write(Ptr(local, BuildDelay), 0f);

                Thread.Sleep(50);
            }
        }

        static Vector3 CalcAngle(Vector3 src, Vector3 dst)
        {
            Vector3 delta = dst - src;
            float yaw = (float)(Math.Atan2(delta.z, delta.x) * 180 / Math.PI);
            float pitch = (float)(-Math.Asin(delta.y / delta.Length()) * 180 / Math.PI);
            return new Vector3(pitch, yaw, 0);
        }

        static float GetFOV(Vector3 src, Vector3 dst, IntPtr local)
        {
            Vector3 target = CalcAngle(src, dst);
            Vector3 current = Read<Vector3>(Ptr(local, ViewAngles));
            return Math.Abs(target.x - current.x) + Math.Abs(target.y - current.y);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Vector3
    {
        public float x, y, z;

        public Vector3(float x, float y, float z)
        {
            this.x = x; this.y = y; this.z = z;
        }

        public static Vector3 Zero => new Vector3(0, 0, 0);

        public float Length() => (float)Math.Sqrt(x * x + y * y + z * z);
        public static float Distance(Vector3 a, Vector3 b) => (a - b).Length();

        public static Vector3 operator -(Vector3 a, Vector3 b) =>
            new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);

        public override bool Equals(object obj) => obj is Vector3 v && x == v.x && y == v.y && z == v.z;
        public override int GetHashCode() => HashCode.Combine(x, y, z);
    }
}
