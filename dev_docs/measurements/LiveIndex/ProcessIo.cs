using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

/// <summary>Windows counts process I/O requests including those served from the OS cache.</summary>
[StructLayout(LayoutKind.Sequential)]
readonly struct ProcessIo
{
   public readonly ulong ReadOperations, WriteOperations, OtherOperations, BytesRead, BytesWritten, OtherBytes;

   [DllImport("kernel32.dll", SetLastError = true)]
   static extern bool GetProcessIoCounters(IntPtr process, out ProcessIo io);

   public static ProcessIo Read(Process process) =>
      GetProcessIoCounters(process.Handle, out var io) ? io : throw new Win32Exception();
}
