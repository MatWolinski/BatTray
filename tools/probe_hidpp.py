"""Windows HID probe in pure Python (ctypes -> hid.dll / setupapi).

Why this exists: Windows App Control blocks unsigned, locally built .NET binaries on some
machines. python.exe is signed and this file is plain text, so nothing unsigned is executed.

Default mode is READ-ONLY: it lists HID devices and sends nothing.
With --hidpp it sends only IRoot.GetFeature (HID++ 2.0 feature 0x0000, function 0) to Logitech
HID++ interfaces: a question about which feature index the device uses, never a command that
changes a setting. Output contains no serial numbers and no device paths.

Usage:
    py tools\\probe_hidpp.py
    py tools\\probe_hidpp.py --hidpp
    py tools\\probe_hidpp.py --battery

--battery additionally sends read-only requests to receiver slot 1: the device name (feature 0x0005,
functions 0 and 1) and UnifiedBattery (0x1004, functions 0 and 1). Nothing is written or changed.
"""
from __future__ import annotations

import argparse
import ctypes
import sys
from ctypes import wintypes

LOGITECH_VID = 0x046D
SOFTWARE_ID = 0x07
REPLY_TIMEOUT_MS = 800
LONG_REPORT_ID = 0x11
LONG_REPORT_LENGTH = 20

# 1..6 = devices paired to a receiver, 0xFF = the receiver itself / a directly connected device.
DEVICE_INDEXES = (1, 2, 3, 4, 5, 6, 0xFF)

# Feature IDs we ask about: battery candidates plus identification helpers.
FEATURES = (
    (0x0001, "FeatureSet"),
    (0x0003, "DeviceFwVersion"),
    (0x0005, "DeviceNameType"),
    (0x1000, "BatteryLevelStatus"),
    (0x1001, "BatteryVoltage"),
    (0x1004, "UnifiedBattery"),
)


# --------------------------------------------------------------------------------------
# HID++ 2.0 IRoot.GetFeature frames (mirrors src/Peritray.Core/Drivers/Hidpp/HidppRoot.cs)
# --------------------------------------------------------------------------------------

def build_get_feature(device_index: int, feature_id: int, software_id: int = SOFTWARE_ID) -> bytes:
    frame = bytearray(LONG_REPORT_LENGTH)
    frame[0] = LONG_REPORT_ID
    frame[1] = device_index
    frame[2] = 0x00                      # IRoot is always at feature index 0
    frame[3] = software_id & 0x0F        # function 0 (GetFeature) in the high nibble
    frame[4] = (feature_id >> 8) & 0xFF
    frame[5] = feature_id & 0xFF
    return bytes(frame)


def parse_get_feature_reply(report: bytes, device_index: int, feature_id: int,
                            software_id: int = SOFTWARE_ID):
    """Returns None if the report is not the answer to this request (e.g. a notification),
    otherwise ("supported"|"not_supported"|"error", feature_index, version, error_code)."""
    if len(report) < 7 or report[0] not in (0x10, 0x11, 0x12) or report[1] != device_index:
        return None
    sw = software_id & 0x0F
    if report[2] in (0x8F, 0xFF):        # HID++ 1.0 / 2.0 error frame
        if report[3] != 0x00 or report[4] != sw:
            return None
        return ("error", 0, 0, report[5])
    if report[2] != 0x00 or report[3] != sw:
        return None
    index = report[4]
    supported = index != 0 or feature_id == 0x0000
    return ("supported" if supported else "not_supported", index, report[6], 0)


def build_call(device_index: int, feature_index: int, function: int, params: bytes = b"",
               software_id: int = SOFTWARE_ID) -> bytes:
    """Generic HID++ 2.0 long request: [0x11, device, feature index, function<<4 | sw, params...]."""
    frame = bytearray(LONG_REPORT_LENGTH)
    frame[0] = LONG_REPORT_ID
    frame[1] = device_index
    frame[2] = feature_index
    frame[3] = ((function & 0x0F) << 4) | (software_id & 0x0F)
    frame[4:4 + len(params)] = params
    return bytes(frame)


def parse_call_reply(report: bytes, device_index: int, feature_index: int, function: int,
                     software_id: int = SOFTWARE_ID):
    """None if unrelated; ("ok", payload) with the 16 parameter bytes; or ("error", code)."""
    if len(report) < 7 or report[0] not in (0x10, 0x11, 0x12) or report[1] != device_index:
        return None
    func_sw = ((function & 0x0F) << 4) | (software_id & 0x0F)
    if report[2] in (0x8F, 0xFF):
        if report[3] != feature_index or report[4] != func_sw:
            return None
        return ("error", report[5])
    if report[2] != feature_index or report[3] != func_sw:
        return None
    return ("ok", bytes(report[4:20]))


# --------------------------------------------------------------------------------------
# Windows plumbing
# --------------------------------------------------------------------------------------

GENERIC_READ = 0x80000000
GENERIC_WRITE = 0x40000000
FILE_SHARE_READ = 1
FILE_SHARE_WRITE = 2
OPEN_EXISTING = 3
FILE_FLAG_OVERLAPPED = 0x40000000
DIGCF_PRESENT = 0x02
DIGCF_DEVICEINTERFACE = 0x10
ERROR_IO_PENDING = 997
WAIT_OBJECT_0 = 0
HIDP_STATUS_SUCCESS = 0x110000
INVALID_HANDLE = ctypes.c_void_p(-1).value


class GUID(ctypes.Structure):
    _fields_ = [("Data1", wintypes.DWORD), ("Data2", wintypes.WORD),
                ("Data3", wintypes.WORD), ("Data4", ctypes.c_ubyte * 8)]


class SP_DEVICE_INTERFACE_DATA(ctypes.Structure):
    _fields_ = [("cbSize", wintypes.DWORD), ("InterfaceClassGuid", GUID),
                ("Flags", wintypes.DWORD), ("Reserved", ctypes.c_void_p)]


class HIDD_ATTRIBUTES(ctypes.Structure):
    _fields_ = [("Size", wintypes.ULONG), ("VendorID", wintypes.USHORT),
                ("ProductID", wintypes.USHORT), ("VersionNumber", wintypes.USHORT)]


class HIDP_CAPS(ctypes.Structure):
    _fields_ = [("Usage", wintypes.USHORT), ("UsagePage", wintypes.USHORT),
                ("InputReportByteLength", wintypes.USHORT),
                ("OutputReportByteLength", wintypes.USHORT),
                ("FeatureReportByteLength", wintypes.USHORT),
                ("Reserved", wintypes.USHORT * 17),
                ("NumberLinkCollectionNodes", wintypes.USHORT)] + [
        (name, wintypes.USHORT) for name in (
            "NumberInputButtonCaps", "NumberInputValueCaps", "NumberInputDataIndices",
            "NumberOutputButtonCaps", "NumberOutputValueCaps", "NumberOutputDataIndices",
            "NumberFeatureButtonCaps", "NumberFeatureValueCaps", "NumberFeatureDataIndices")]


class OVERLAPPED(ctypes.Structure):
    _fields_ = [("Internal", ctypes.c_void_p), ("InternalHigh", ctypes.c_void_p),
                ("Offset", wintypes.DWORD), ("OffsetHigh", wintypes.DWORD),
                ("hEvent", wintypes.HANDLE)]


def _load_dlls():
    k32 = ctypes.WinDLL("kernel32", use_last_error=True)
    hid = ctypes.WinDLL("hid", use_last_error=True)
    sa = ctypes.WinDLL("setupapi", use_last_error=True)
    H, P, V = wintypes.HANDLE, ctypes.POINTER, ctypes.c_void_p

    k32.CreateFileW.argtypes = [wintypes.LPCWSTR, wintypes.DWORD, wintypes.DWORD, V,
                                wintypes.DWORD, wintypes.DWORD, H]
    k32.CreateFileW.restype = V
    k32.CloseHandle.argtypes = [V]
    k32.CreateEventW.argtypes = [V, wintypes.BOOL, wintypes.BOOL, wintypes.LPCWSTR]
    k32.CreateEventW.restype = V
    k32.ReadFile.argtypes = [V, V, wintypes.DWORD, P(wintypes.DWORD), P(OVERLAPPED)]
    k32.WriteFile.argtypes = [V, V, wintypes.DWORD, P(wintypes.DWORD), P(OVERLAPPED)]
    k32.WaitForSingleObject.argtypes = [V, wintypes.DWORD]
    k32.CancelIoEx.argtypes = [V, P(OVERLAPPED)]
    k32.GetOverlappedResult.argtypes = [V, P(OVERLAPPED), P(wintypes.DWORD), wintypes.BOOL]
    k32.ResetEvent.argtypes = [V]

    hid.HidD_GetHidGuid.argtypes = [P(GUID)]
    hid.HidD_GetAttributes.argtypes = [V, P(HIDD_ATTRIBUTES)]
    hid.HidD_GetPreparsedData.argtypes = [V, P(V)]
    hid.HidD_FreePreparsedData.argtypes = [V]
    hid.HidP_GetCaps.argtypes = [V, P(HIDP_CAPS)]
    hid.HidP_GetCaps.restype = ctypes.c_long
    hid.HidD_GetProductString.argtypes = [V, V, wintypes.ULONG]

    sa.SetupDiGetClassDevsW.argtypes = [P(GUID), wintypes.LPCWSTR, V, wintypes.DWORD]
    sa.SetupDiGetClassDevsW.restype = V
    sa.SetupDiEnumDeviceInterfaces.argtypes = [V, V, P(GUID), wintypes.DWORD,
                                               P(SP_DEVICE_INTERFACE_DATA)]
    sa.SetupDiGetDeviceInterfaceDetailW.argtypes = [V, P(SP_DEVICE_INTERFACE_DATA), V,
                                                    wintypes.DWORD, P(wintypes.DWORD), V]
    sa.SetupDiDestroyDeviceInfoList.argtypes = [V]
    return k32, hid, sa


class HidInterface:
    """One HID top-level collection. Holds only what we print; the path is never printed."""

    def __init__(self, path, vid, pid, usage_page, usage, in_len, out_len, feat_len, product):
        self.path, self.vid, self.pid = path, vid, pid
        self.usage_page, self.usage = usage_page, usage
        self.in_len, self.out_len, self.feat_len = in_len, out_len, feat_len
        self.product = product


def enumerate_interfaces(k32, hid, sa):
    guid = GUID()
    hid.HidD_GetHidGuid(ctypes.byref(guid))
    info = sa.SetupDiGetClassDevsW(ctypes.byref(guid), None, None,
                                   DIGCF_PRESENT | DIGCF_DEVICEINTERFACE)
    if info in (None, INVALID_HANDLE):
        return []
    found = []
    try:
        i = 0
        while True:
            data = SP_DEVICE_INTERFACE_DATA()
            data.cbSize = ctypes.sizeof(SP_DEVICE_INTERFACE_DATA)
            if not sa.SetupDiEnumDeviceInterfaces(info, None, ctypes.byref(guid), i,
                                                  ctypes.byref(data)):
                break
            i += 1
            needed = wintypes.DWORD(0)
            sa.SetupDiGetDeviceInterfaceDetailW(info, ctypes.byref(data), None, 0,
                                                ctypes.byref(needed), None)
            if needed.value < 8:
                continue
            buf = ctypes.create_string_buffer(needed.value)
            # cbSize of SP_DEVICE_INTERFACE_DETAIL_DATA_W is 8 on 64-bit, 6 on 32-bit.
            ctypes.c_uint32.from_buffer(buf).value = 8 if ctypes.sizeof(ctypes.c_void_p) == 8 else 6
            if not sa.SetupDiGetDeviceInterfaceDetailW(info, ctypes.byref(data), buf,
                                                       needed.value, None, None):
                continue
            path = ctypes.wstring_at(ctypes.addressof(buf) + 4)
            iface = _describe(k32, hid, path)
            if iface:
                found.append(iface)
    finally:
        sa.SetupDiDestroyDeviceInfoList(info)
    return sorted(found, key=lambda d: (d.vid, d.pid, d.usage_page, d.usage))


def _describe(k32, hid, path):
    # Access 0: lets us query attributes without being able to read or write the device.
    h = k32.CreateFileW(path, 0, FILE_SHARE_READ | FILE_SHARE_WRITE, None, OPEN_EXISTING, 0, None)
    if h in (None, INVALID_HANDLE):
        return None
    try:
        attrs = HIDD_ATTRIBUTES()
        attrs.Size = ctypes.sizeof(attrs)
        if not hid.HidD_GetAttributes(h, ctypes.byref(attrs)):
            return None
        usage_page = usage = in_len = out_len = feat_len = 0
        pre = ctypes.c_void_p()
        if hid.HidD_GetPreparsedData(h, ctypes.byref(pre)):
            caps = HIDP_CAPS()
            if hid.HidP_GetCaps(pre, ctypes.byref(caps)) == HIDP_STATUS_SUCCESS:
                usage_page, usage = caps.UsagePage, caps.Usage
                in_len, out_len = caps.InputReportByteLength, caps.OutputReportByteLength
                feat_len = caps.FeatureReportByteLength
            hid.HidD_FreePreparsedData(pre)
        name = ctypes.create_unicode_buffer(126)
        product = name.value if hid.HidD_GetProductString(h, name, ctypes.sizeof(name)) else "?"
        return HidInterface(path, attrs.VendorID, attrs.ProductID, usage_page, usage,
                            in_len, out_len, feat_len, product)
    finally:
        k32.CloseHandle(h)


def is_hidpp_long_interface(d: HidInterface) -> bool:
    return (d.vid == LOGITECH_VID and d.usage_page >= 0xFF00
            and d.out_len >= LONG_REPORT_LENGTH and d.in_len >= LONG_REPORT_LENGTH)


# --------------------------------------------------------------------------------------
# HID++ I/O
# --------------------------------------------------------------------------------------

class Channel:
    """Overlapped read/write on one HID++ interface, with a read timeout."""

    def __init__(self, k32, d: HidInterface):
        self.k32, self.d = k32, d
        self.handle = k32.CreateFileW(d.path, GENERIC_READ | GENERIC_WRITE,
                                      FILE_SHARE_READ | FILE_SHARE_WRITE, None, OPEN_EXISTING,
                                      FILE_FLAG_OVERLAPPED, None)
        if self.handle in (None, INVALID_HANDLE):
            raise OSError(ctypes.get_last_error(), "CreateFile failed")
        self.event = k32.CreateEventW(None, True, False, None)

    def close(self):
        self.k32.CloseHandle(self.handle)
        self.k32.CloseHandle(self.event)

    def _wait(self, ovl, timeout_ms):
        err = ctypes.get_last_error()
        if err != ERROR_IO_PENDING:
            return None
        if self.k32.WaitForSingleObject(self.event, timeout_ms) != WAIT_OBJECT_0:
            self.k32.CancelIoEx(self.handle, ctypes.byref(ovl))
            done = wintypes.DWORD(0)
            self.k32.GetOverlappedResult(self.handle, ctypes.byref(ovl), ctypes.byref(done), True)
            return None
        done = wintypes.DWORD(0)
        if not self.k32.GetOverlappedResult(self.handle, ctypes.byref(ovl), ctypes.byref(done), False):
            return None
        return done.value

    def write(self, frame: bytes) -> bool:
        buf = ctypes.create_string_buffer(frame.ljust(self.d.out_len, b"\x00"), self.d.out_len)
        ovl = OVERLAPPED()
        ovl.hEvent = self.event
        self.k32.ResetEvent(self.event)
        written = wintypes.DWORD(0)
        ctypes.set_last_error(0)
        ok = self.k32.WriteFile(self.handle, buf, self.d.out_len, ctypes.byref(written),
                                ctypes.byref(ovl))
        if ok:
            return True
        return self._wait(ovl, 1000) is not None

    def read(self, timeout_ms: int):
        buf = ctypes.create_string_buffer(self.d.in_len)
        ovl = OVERLAPPED()
        ovl.hEvent = self.event
        self.k32.ResetEvent(self.event)
        got = wintypes.DWORD(0)
        ctypes.set_last_error(0)
        ok = self.k32.ReadFile(self.handle, buf, self.d.in_len, ctypes.byref(got),
                               ctypes.byref(ovl))
        n = got.value if ok else self._wait(ovl, timeout_ms)
        return None if n is None else buf.raw[:n]


def ask(chan: Channel, device_index: int, feature_id: int):
    import time
    if not chan.write(build_get_feature(device_index, feature_id)):
        return None
    deadline = time.monotonic() + REPLY_TIMEOUT_MS / 1000
    while True:
        remaining = int((deadline - time.monotonic()) * 1000)
        if remaining <= 0:
            return None
        report = chan.read(remaining)
        if report is None:
            return None
        reply = parse_get_feature_reply(report, device_index, feature_id)
        if reply is not None:
            return reply        # anything else is a notification: keep waiting


def call(chan: Channel, device_index: int, feature_index: int, function: int, params: bytes = b""):
    import time
    if not chan.write(build_call(device_index, feature_index, function, params)):
        return None
    deadline = time.monotonic() + REPLY_TIMEOUT_MS / 1000
    while True:
        remaining = int((deadline - time.monotonic()) * 1000)
        if remaining <= 0:
            return None
        report = chan.read(remaining)
        if report is None:
            return None
        reply = parse_call_reply(report, device_index, feature_index, function)
        if reply is not None:
            return reply


def describe_reply(reply) -> str:
    if reply is None:
        return "no answer"
    kind, index, version, error = reply
    if kind == "supported":
        return f"supported, feature index 0x{index:02X}, version {version}"
    if kind == "not_supported":
        return "not supported"
    return f"error 0x{error:02X}"


def probe_hidpp(k32, interfaces) -> None:
    print("HID++ probe: sends only IRoot.GetFeature (read-only question) to Logitech interfaces.")
    print("Close Logitech G HUB first if opening fails. Output contains no serials or paths.\n")
    targets = [d for d in interfaces if is_hidpp_long_interface(d)]
    if not targets:
        print("No Logitech HID++ interface (long output report) found.")
        return
    for d in targets:
        print(f"== {d.vid:04X}:{d.pid:04X}  {d.product}  "
              f"(usage {d.usage_page:04X}:{d.usage:04X}, in/out {d.in_len}/{d.out_len})")
        try:
            chan = Channel(k32, d)
        except OSError as e:
            print(f"   cannot open: Win32 error {e.errno}")
            continue
        try:
            for index in DEVICE_INDEXES:
                root = ask(chan, index, 0x0000)
                if root is None:
                    print(f"   index 0x{index:02X}: no answer")
                    continue
                if root[0] == "error":
                    print(f"   index 0x{index:02X}: error 0x{root[3]:02X}")
                    continue
                print(f"   index 0x{index:02X}: HID++ 2.0 device answered")
                for feature_id, name in FEATURES:
                    print(f"      0x{feature_id:04X} {name:<20} "
                          f"{describe_reply(ask(chan, index, feature_id))}")
        finally:
            chan.close()


BATTERY_SLOT = 1


def _feature_index(chan, slot, feature_id):
    reply = ask(chan, slot, feature_id)
    return reply[1] if reply and reply[0] == "supported" else None


def _show(label, reply):
    if reply is None:
        print(f"      {label}: no answer")
    elif reply[0] == "error":
        print(f"      {label}: error 0x{reply[1]:02X}")
    else:
        print(f"      {label}: {reply[1][:8].hex(' ')}")


def read_device_name(chan, slot, name_index):
    count = call(chan, slot, name_index, 0)                  # GetCount
    if not count or count[0] != "ok":
        return None
    length, name = count[1][0], b""
    while len(name) < length:
        part = call(chan, slot, name_index, 1, bytes([len(name)]))   # GetDeviceName(charIndex)
        if not part or part[0] != "ok":
            break
        name += part[1]                                              # up to 16 chars per answer
    return name[:length].decode("ascii", "replace")


def probe_battery(k32, interfaces) -> None:
    print("Battery probe: sends read-only requests to receiver slot "
          f"{BATTERY_SLOT}: device name (0x0005 fn 0/1), UnifiedBattery (0x1004) fn 0 and fn 1.")
    print("Wake the mouse first (move it). Output contains no serials or paths.\n")
    targets = [d for d in interfaces if is_hidpp_long_interface(d)]
    if not targets:
        print("No Logitech HID++ interface (long output report) found.")
        return
    for d in targets:
        print(f"== {d.vid:04X}:{d.pid:04X}  {d.product}")
        try:
            chan = Channel(k32, d)
        except OSError as e:
            print(f"   cannot open: Win32 error {e.errno}")
            continue
        try:
            name_index = _feature_index(chan, BATTERY_SLOT, 0x0005)
            if name_index is None:
                print(f"   slot {BATTERY_SLOT}: no device name feature (or no answer)")
            else:
                print(f"   slot {BATTERY_SLOT}: device name = {read_device_name(chan, BATTERY_SLOT, name_index)!r}")
            bat_index = _feature_index(chan, BATTERY_SLOT, 0x1004)
            if bat_index is None:
                print("   UnifiedBattery (0x1004) not available on this slot")
                continue
            print(f"   UnifiedBattery at feature index 0x{bat_index:02X}; first 8 payload bytes:")
            _show("GetCapabilities (fn 0)", call(chan, BATTERY_SLOT, bat_index, 0))
            status = call(chan, BATTERY_SLOT, bat_index, 1)
            _show("GetStatus       (fn 1)", status)
            if status and status[0] == "ok":
                soc, level, charging, ext = status[1][:4]
                print(f"      tentative reading (layout from Solaar, UNVERIFIED): "
                      f"charge={soc}%, level_flags=0x{level:02X}, charging_status={charging}, "
                      f"external_power={ext}")
        finally:
            chan.close()


def list_devices(interfaces) -> None:
    print("VID:PID   UsagePage:Usage  In/Out/Feat  Product")
    for d in interfaces:
        print(f"{d.vid:04X}:{d.pid:04X}  {d.usage_page:04X}:{d.usage:04X}        "
              f"{d.in_len}/{d.out_len}/{d.feat_len}  {d.product}")


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--hidpp", action="store_true",
                        help="send IRoot.GetFeature questions to Logitech HID++ interfaces")
    parser.add_argument("--battery", action="store_true",
                        help="read device name and UnifiedBattery (0x1004) status from receiver slot 1")
    args = parser.parse_args()
    if sys.platform != "win32":
        print("Run this on Windows: it needs hid.dll.", file=sys.stderr)
        return 1
    k32, hid, sa = _load_dlls()
    interfaces = enumerate_interfaces(k32, hid, sa)
    if args.battery:
        probe_battery(k32, interfaces)
    elif args.hidpp:
        probe_hidpp(k32, interfaces)
    else:
        list_devices(interfaces)
    return 0


if __name__ == "__main__":
    sys.exit(main())
