"""Start the probe on the existing isolated Windows desktop, before COM creates any windows."""
import ctypes as c
from ctypes import wintypes as w
import subprocess
import sys


class Startup(c.Structure):
    _fields_ = [
        ("cb", w.DWORD), ("reserved", w.LPWSTR), ("desktop", w.LPWSTR), ("title", w.LPWSTR),
        ("position_size_and_flags", w.DWORD * 8), ("show", w.WORD), ("reserved_size", w.WORD),
        ("reserved2", c.c_void_p), ("standard_handles", w.HANDLE * 3)
    ]


class Process(c.Structure):
    _fields_ = [("process", w.HANDLE), ("thread", w.HANDLE), ("pid", w.DWORD), ("tid", w.DWORD)]


kernel = c.WinDLL("kernel32", use_last_error=True)
kernel.CreateProcessW.argtypes = [w.LPCWSTR, w.LPWSTR, c.c_void_p, c.c_void_p, w.BOOL, w.DWORD,
                                  c.c_void_p, w.LPCWSTR, c.POINTER(Startup), c.POINTER(Process)]
kernel.WaitForSingleObject.argtypes = [w.HANDLE, w.DWORD]
kernel.GetExitCodeProcess.argtypes = [w.HANDLE, c.POINTER(w.DWORD)]
kernel.CloseHandle.argtypes = [w.HANDLE]
info = Startup(cb=c.sizeof(Startup), desktop="DesktopEnvironments.WindowsLookedAt")
process = Process()
command = c.create_unicode_buffer(subprocess.list2cmdline(sys.argv[1:]))
if not kernel.CreateProcessW(sys.argv[1], command, None, None, False, subprocess.CREATE_NO_WINDOW,
                             None, None, c.byref(info), c.byref(process)):
    raise c.WinError(c.get_last_error())
try:
    if kernel.WaitForSingleObject(process.process, 180000) != 0:
        raise TimeoutError(f"Trial process {process.pid} did not finish in three minutes")
    status = w.DWORD()
    if not kernel.GetExitCodeProcess(process.process, c.byref(status)):
        raise c.WinError(c.get_last_error())
    if status.value:
        raise RuntimeError(f"Trial exited with {status.value:#x}")
finally:
    kernel.CloseHandle(process.thread)
    kernel.CloseHandle(process.process)
