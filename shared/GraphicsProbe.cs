using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

internal static class GraphicsProbe {
    internal const int ApiAuto = 0;
    internal const int ApiOpenGL = 1;
    internal const int ApiVulkan = 2;

    internal const int PerfHigh = 0;
    internal const int PerfBalanced = 1;
    internal const int PerfLow = 2;
    internal const int PerfUltraLow = 3;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr LoadLibraryW(string name);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool FreeLibrary(IntPtr module);
    [DllImport("kernel32.dll", CharSet = CharSet.Ansi, ExactSpelling = true, SetLastError = true)]
    static extern IntPtr GetProcAddress(IntPtr module, string name);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int FnVkCreateInstance(IntPtr createInfo, IntPtr allocator, out IntPtr instance);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate void FnVkDestroyInstance(IntPtr instance, IntPtr allocator);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int FnVkEnumeratePhysicalDevices(IntPtr instance, ref uint count, IntPtr devices);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate void FnVkGetPhysicalDeviceProperties(IntPtr physicalDevice, IntPtr properties);

    static readonly object cacheLock = new object();
    static bool vkChecked, vkSupported;
    static string vkDevice = "", vkReason = "";
    static bool glChecked, glSupported;
    static string glReason = "";

    internal static string ApiLabel(int api) {
        switch (api) {
            case ApiOpenGL: return "OpenGL";
            case ApiVulkan: return "Vulkan";
            case ApiAuto: return "自动选择";
            default: return "软件渲染";
        }
    }

    internal static bool HasVulkan(out string deviceName, out string reason) {
        lock (cacheLock) {
            if (!vkChecked) {
                vkChecked = true;
                vkSupported = ProbeVulkanInternal(out vkDevice, out vkReason);
            }
            deviceName = vkDevice;
            reason = vkReason;
            return vkSupported;
        }
    }

    internal static bool HasOpenGL(out string reason) {
        lock (cacheLock) {
            if (!glChecked) {
                glChecked = true;
                IntPtr lib = LoadLibraryW("opengl32.dll");
                if (lib != IntPtr.Zero) {
                    glSupported = true;
                    glReason = "";
                    FreeLibrary(lib);
                } else {
                    glSupported = false;
                    glReason = "系统缺少 opengl32.dll，无法使用 OpenGL。";
                }
            }
            reason = glReason;
            return glSupported;
        }
    }

    static bool ProbeVulkanInternal(out string deviceName, out string reason) {
        deviceName = "";
        reason = "";
        IntPtr lib = LoadLibraryW("vulkan-1.dll");
        if (lib == IntPtr.Zero) {
            reason = "未检测到系统 Vulkan 运行库 (vulkan-1.dll)，可能需要更新显卡驱动。";
            return false;
        }
        IntPtr instance = IntPtr.Zero;
        FnVkDestroyInstance destroy = null;
        try {
            IntPtr pCreate = GetProcAddress(lib, "vkCreateInstance");
            IntPtr pDestroy = GetProcAddress(lib, "vkDestroyInstance");
            IntPtr pEnum = GetProcAddress(lib, "vkEnumeratePhysicalDevices");
            IntPtr pProps = GetProcAddress(lib, "vkGetPhysicalDeviceProperties");
            if (pCreate == IntPtr.Zero || pDestroy == IntPtr.Zero || pEnum == IntPtr.Zero || pProps == IntPtr.Zero) {
                reason = "系统 Vulkan 运行库版本不完整，缺少必要入口函数。";
                return false;
            }
            var create = (FnVkCreateInstance)Marshal.GetDelegateForFunctionPointer(pCreate, typeof(FnVkCreateInstance));
            destroy = (FnVkDestroyInstance)Marshal.GetDelegateForFunctionPointer(pDestroy, typeof(FnVkDestroyInstance));
            var enumerate = (FnVkEnumeratePhysicalDevices)Marshal.GetDelegateForFunctionPointer(pEnum, typeof(FnVkEnumeratePhysicalDevices));
            var getProps = (FnVkGetPhysicalDeviceProperties)Marshal.GetDelegateForFunctionPointer(pProps, typeof(FnVkGetPhysicalDeviceProperties));

            // VkApplicationInfo (48 bytes on x64): sType=0, pNext=0, pAppName=0, appVer=0, pEngine=0, engineVer=0, apiVersion=VK_API_VERSION_1_1 (0x00401000)
            // VkInstanceCreateInfo (64 bytes on x64): sType=1, pNext=0, flags=0, pApplicationInfo=appInfo
            IntPtr appInfo = Marshal.AllocHGlobal(48);
            IntPtr createInfo = Marshal.AllocHGlobal(64);
            try {
                for (int i = 0; i < 48; i++) Marshal.WriteByte(appInfo, i, 0);
                for (int i = 0; i < 64; i++) Marshal.WriteByte(createInfo, i, 0);
                Marshal.WriteInt32(appInfo, 0, 0); // VK_STRUCTURE_TYPE_APPLICATION_INFO
                Marshal.WriteInt32(appInfo, 40, (1 << 22) | (1 << 12)); // Vulkan 1.1
                Marshal.WriteInt32(createInfo, 0, 1); // VK_STRUCTURE_TYPE_INSTANCE_CREATE_INFO
                Marshal.WriteIntPtr(createInfo, 24, appInfo);

                int res = create(createInfo, IntPtr.Zero, out instance);
                if (res != 0 || instance == IntPtr.Zero) {
                    // Retry with Vulkan 1.0 in case driver only exposes 1.0 instance creation
                    Marshal.WriteInt32(appInfo, 40, (1 << 22));
                    res = create(createInfo, IntPtr.Zero, out instance);
                    if (res != 0 || instance == IntPtr.Zero) {
                        reason = "无法初始化 Vulkan 实例（错误码 " + res + "），当前显卡驱动可能不支持 Vulkan。";
                        return false;
                    }
                }
            } finally {
                Marshal.FreeHGlobal(appInfo);
                Marshal.FreeHGlobal(createInfo);
            }

            uint count = 0;
            int er = enumerate(instance, ref count, IntPtr.Zero);
            if (er != 0 || count == 0) {
                reason = "未检测到支持 Vulkan 的物理显卡设备。";
                return false;
            }
            if (count > 16) count = 16;
            IntPtr devs = Marshal.AllocHGlobal((int)count * IntPtr.Size);
            IntPtr props = Marshal.AllocHGlobal(1024);
            try {
                er = enumerate(instance, ref count, devs);
                if (er != 0 || count == 0) {
                    reason = "无法枚举支持 Vulkan 的显卡设备。";
                    return false;
                }
                IntPtr first = Marshal.ReadIntPtr(devs, 0);
                for (int i = 0; i < 1024; i++) Marshal.WriteByte(props, i, 0);
                getProps(first, props);
                // VkPhysicalDeviceProperties: apiVersion(0), driverVersion(4), vendorID(8), deviceID(12), deviceType(16), deviceName[256](20)
                byte[] nameBytes = new byte[256];
                Marshal.Copy(IntPtr.Add(props, 20), nameBytes, 0, 256);
                int len = Array.IndexOf(nameBytes, (byte)0);
                if (len < 0) len = 256;
                deviceName = Encoding.UTF8.GetString(nameBytes, 0, len).Trim();
                return true;
            } finally {
                Marshal.FreeHGlobal(devs);
                Marshal.FreeHGlobal(props);
            }
        } catch (Exception ex) {
            reason = "检测 Vulkan 支持失败：" + ex.Message;
            return false;
        } finally {
            try { if (instance != IntPtr.Zero && destroy != null) destroy(instance, IntPtr.Zero); } catch { }
            FreeLibrary(lib);
        }
    }

    internal static int ReadConfiguredApi(int generation) {
        object val = AppDomain.CurrentDomain.GetData("ShinyPilot.GraphicsApi." + generation);
        if (val is int) {
            int n = (int)val;
            if (n >= ApiAuto && n <= ApiVulkan) return n;
        }
        return ApiAuto;
    }

    internal static int ReadPerfMode() {
        object val = AppDomain.CurrentDomain.GetData("ShinyPilot.PerfMode");
        if (val is int) {
            int n = (int)val;
            if (n >= PerfHigh && n <= PerfUltraLow) return n;
        }
        object legacy = AppDomain.CurrentDomain.GetData("ShinyPilot.Trials7.Mode");
        if (legacy is int) {
            int n = (int)legacy;
            if (n >= 0 && n <= 3) return n;
        }
        return PerfLow;
    }
}
