using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using R3;
using RedBird.Abstractions.Hooks;
using RedBird.Abstractions.Hooks.Transaction;
using RedBird.Backends.NativeX64;
using RedBird.Core.Memory;
using RedBird.X64.Assembly;
using RedBird.X64.Hooks;
using RedBird.X64.Hooks.Context;
using RedBird.X64.Hooks.Transaction;
using SHCDESE.API;
using SHCDESE.API.LowLevel;
using SHCDESE.EventAPI;
using SHCDESE.EventAPI.Buildings;
using SHCDESE.Interop;

namespace SHCDEExpandedStorage
{
    [BepInPlugin("SHCDEExpandedStorage", "Expanded Storage", "0.1.0")]
    [BepInDependency("000shcdese")]
    [BepInDependency("ByzantineArmorerUI", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed unsafe class ExpandedStoragePlugin : BaseUnityPlugin
    {
        private const string NativeHash = "fbcb93195fc7efca9bdac5204852efdd76f9818f59a6711750d77c9cef2831e2";
        private const int CapacityTableRva = 0x2e5fa0;
        private const int ArmoryCapacityRva = 0xc6ee7;
        private const int ArmoryFreeRva = 0xc6ff0;
        private const int DrawSiteRva = 0x6e6b8;
        private const int DrawMaxGridRva = 0x6e916;
        private const int DrawMaxLinearRva = 0x6e951;
        private const int BuildingArrayRva = 0x64ccc0c;
        private const int BuildingRecordSize = 0x32c;
        private const int BuildingCount = 4000;
        private static readonly byte[] OriginalDrawBytes = Hex("420fb78403decc4c066683f8247564392dc36450");
        private static readonly byte[] OriginalGridBytes = Hex("412bcd8bc183e0038d144085c9790383c1038b87");
        private static readonly byte[] OriginalLinearBytes = Hex("412bcd8d1488418d48ff03caeb1e8b9768e70402");
        private static ManualLogSource retainedLog;
        private static NativePatch runtime;
        private static IDisposable addSubscription;
        private static bool armoryEnabled;
        private static bool warnedAdd;

        private void Awake()
        {
            retainedLog = Logger;
            CrusaderLibrary.Instance.LibraryLoaded += Start;
        }

        private static void Start(CrusaderLibraryLoadContext context)
        {
            if (runtime != null) return;
            try
            {
                string path = Path.Combine(Paths.GameRootPath,
                    "Stronghold Crusader Definitive Edition_Data", "Plugins", "x86_64", "CrusaderDE.dll");
                using (var stream = File.OpenRead(path))
                using (var sha = SHA256.Create())
                {
                    string actual = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
                    if (actual != NativeHash) throw new InvalidOperationException("Unsupported native game build: " + actual);
                }
                armoryEnabled = !Chainloader.PluginInfos.ContainsKey("ByzantineArmorerUI");
                var candidate = new NativePatch(context.ModuleHandle, armoryEnabled);
                candidate.Install();
                runtime = candidate;
                addSubscription = BuildingR3EventHooks.OnGoodsyardAddGood.Observable.Subscribe(OnAddGood);
                retainedLog.LogInfo("Expanded Storage active: Stockpile x4; Armory " +
                    (armoryEnabled ? "50 to 200" : "unchanged (Byzantine Medium Armor compatibility deferred)") +
                    "; vanilla full-pile visual clamp installed.");
            }
            catch (Exception error)
            {
                addSubscription?.Dispose(); addSubscription = null;
                runtime?.Dispose(); runtime = null;
                retainedLog.LogError("Expanded Storage disabled without modifying capacity: " + error);
            }
        }

        private static void OnAddGood(AddGoodToGoodsyardEventArgs e)
        {
            if (runtime == null || e.Phase != EventHookPhase.Pre || e.BuildingId <= 0) return;
            try
            {
                if (GameBuildingManagerAPI.Instance == null ||
                    !GameBuildingManagerAPI.Instance.TryGetBuildingById(e.BuildingId, out GameBuilding* building) ||
                    building == null || building->r_GlobalId != unchecked((uint)e.BuildingGlobalId)) return;
                int good = (int)e.Good;
                if (building->r_BuildingType == eStructs.STRUCT_GOODS_YARD &&
                    StorageRules.IsStockpileGood(good) && e.Capacity == StorageRules.VanillaGoodCapacity[good])
                    e.Capacity = StorageRules.ExpandedCapacity(good);
                else if (armoryEnabled && building->r_BuildingType == eStructs.STRUCT_ARMOURY &&
                    StorageRules.IsArmoryGood(good) && e.Capacity == StorageRules.VanillaArmoryCapacity)
                    e.Capacity = StorageRules.ExpandedArmoryCapacity;
            }
            catch (Exception error)
            {
                if (!warnedAdd) { warnedAdd = true; retainedLog.LogError("Expanded Storage add-good callback failed: " + error); }
            }
        }

        private static byte[] Hex(string value)
        {
            var result = new byte[value.Length / 2];
            for (int i = 0; i < result.Length; i++) result[i] = Convert.ToByte(value.Substring(i * 2, 2), 16);
            return result;
        }

        private sealed class NativePatch : IDisposable
        {
            private readonly IntPtr imageBase;
            private readonly bool patchArmory;
            private readonly ScanRegion region;
            private readonly HookTransaction transaction;
            private readonly HookHandle<X64InlineHook> drawHook = new HookHandle<X64InlineHook>();
            private readonly HookHandle<X64InlineHook> gridMaxHook = new HookHandle<X64InlineHook>();
            private readonly HookHandle<X64InlineHook> linearMaxHook = new HookHandle<X64InlineHook>();
            private readonly ContextHookDelegate drawCallback;
            private readonly ContextHookDelegate maxCallback;
            private readonly List<KeyValuePair<int, byte[]>> originals = new List<KeyValuePair<int, byte[]>>();
            private bool warnedDraw, warnedMax;

            internal NativePatch(IntPtr module, bool armory)
            {
                imageBase = module; patchArmory = armory;
                drawCallback = OnDraw;
                maxCallback = OnDrawMax;
                region = ScanRegion.FromModule(module, "CrusaderDE.dll (Expanded Storage)");
                transaction = new HookTransaction(region, null, new HookTransactionOptions
                {
                    FailureMode = TransactionFailureMode.RollbackAndThrow,
                    Backend = new NativeDetourBackend(new NativeDetourOptions { SuspendThreadsDuringPatch = false }),
                    OwnsHooks = true
                });
            }

            internal void Install()
            {
                try
                {
                    Require(DrawSiteRva, OriginalDrawBytes);
                    Require(DrawMaxGridRva, OriginalGridBytes);
                    Require(DrawMaxLinearRva, OriginalLinearBytes);
                    for (int good = 0; good < StorageRules.VanillaGoodCapacity.Length; good++)
                    {
                        if (StorageRules.IsStockpileGood(good) || patchArmory && StorageRules.IsArmoryGood(good))
                            Require(CapacityTableRva + good * 4, BitConverter.GetBytes(StorageRules.VanillaGoodCapacity[good]));
                    }
                    if (patchArmory)
                    {
                        Require(ArmoryCapacityRva, BitConverter.GetBytes(StorageRules.VanillaArmoryCapacity));
                        Require(ArmoryFreeRva, BitConverter.GetBytes(StorageRules.VanillaArmoryCapacity));
                    }
                    transaction.AddContextHook(drawHook, HookTarget.FromRva(DrawSiteRva), drawCallback,
                        new ContextHookOptions { Registers = X64SmartCPUContextRegs.Volatile |
                            X64SmartCPUContextRegs.RBX | X64SmartCPUContextRegs.R13,
                            ErrorMode = CallbackErrorMode.LogAndContinue });
                    var maxOptions = new ContextHookOptions { Registers = X64SmartCPUContextRegs.Volatile |
                        X64SmartCPUContextRegs.RBX, ErrorMode = CallbackErrorMode.LogAndContinue };
                    transaction.AddContextHook(gridMaxHook, HookTarget.FromRva(DrawMaxGridRva), maxCallback, maxOptions);
                    transaction.AddContextHook(linearMaxHook, HookTarget.FromRva(DrawMaxLinearRva), maxCallback, maxOptions);
                    if (!transaction.Commit().IsCompleteSuccess || !drawHook.IsInstalled ||
                        !gridMaxHook.IsInstalled || !linearMaxHook.IsInstalled)
                        throw new InvalidOperationException("Stockpile visual hooks failed to install.");
                    for (int good = 0; good < StorageRules.VanillaGoodCapacity.Length; good++)
                    {
                        if (StorageRules.IsStockpileGood(good) || patchArmory && StorageRules.IsArmoryGood(good))
                            PatchInt(CapacityTableRva + good * 4, StorageRules.ExpandedCapacity(good));
                    }
                    if (patchArmory)
                    {
                        PatchInt(ArmoryCapacityRva, StorageRules.ExpandedArmoryCapacity);
                        PatchInt(ArmoryFreeRva, StorageRules.ExpandedArmoryCapacity);
                    }
                }
                catch { Dispose(); throw; }
            }

            private void OnDraw(NativePointer<X64SmartCPUContext> context)
            {
                try
                {
                    var regs = context.Pointer;
                    if (regs == null || regs->R8 != unchecked((ulong)imageBase.ToInt64()) ||
                        regs->RBX >= (ulong)(BuildingRecordSize * BuildingCount) ||
                        regs->RBX % BuildingRecordSize != 0) return;
                    IntPtr building = IntPtr.Add(imageBase, BuildingArrayRva + checked((int)regs->RBX));
                    if (Marshal.ReadInt16(building, 0xd2) != (short)eStructs.STRUCT_GOODS_YARD) return;
                    int good = Marshal.ReadInt16(building, 0x18c);
                    if (!StorageRules.IsStockpileGood(good)) return;
                    int tileOffset = Marshal.ReadInt16(building, 0x9c);
                    int actualAfterOffset = unchecked((int)regs->R13);
                    int visible = StorageRules.VisibleAmount(good, actualAfterOffset, tileOffset);
                    if (visible != actualAfterOffset) regs->R13 = unchecked((uint)visible);
                }
                catch (Exception error)
                {
                    if (!warnedDraw) { warnedDraw = true; retainedLog.LogError("Expanded Storage visual hook failed: " + error); }
                }
            }

            private void OnDrawMax(NativePointer<X64SmartCPUContext> context)
            {
                try
                {
                    var regs = context.Pointer;
                    if (regs == null || regs->R10 != unchecked((ulong)imageBase.ToInt64()) ||
                        regs->RBX >= (ulong)(BuildingRecordSize * BuildingCount) ||
                        regs->RBX % BuildingRecordSize != 0) return;
                    IntPtr building = IntPtr.Add(imageBase, BuildingArrayRva + checked((int)regs->RBX));
                    if (Marshal.ReadInt16(building, 0xd2) != (short)eStructs.STRUCT_GOODS_YARD) return;
                    int good = Marshal.ReadInt16(building, 0x18c);
                    if (StorageRules.IsStockpileGood(good))
                        regs->RCX = (uint)StorageRules.VisibleMax(good, unchecked((int)regs->RCX));
                }
                catch (Exception error)
                {
                    if (!warnedMax) { warnedMax = true; retainedLog.LogError("Expanded Storage visual-max hook failed: " + error); }
                }
            }

            private void Require(int rva, byte[] expected)
            {
                byte[] actual = new byte[expected.Length];
                Marshal.Copy(IntPtr.Add(imageBase, rva), actual, 0, actual.Length);
                if (!actual.SequenceEqual(expected))
                    throw new InvalidOperationException("Native site 0x" + rva.ToString("X") + " differs; refusing patch.");
            }

            private void PatchInt(int rva, int value)
            {
                IntPtr address = IntPtr.Add(imageBase, rva);
                byte[] original = new byte[4]; Marshal.Copy(address, original, 0, 4);
                Write(address, BitConverter.GetBytes(value));
                originals.Add(new KeyValuePair<int, byte[]>(rva, original));
                if (Marshal.ReadInt32(address) != value)
                    throw new InvalidOperationException("Native capacity readback failed at 0x" + rva.ToString("X"));
            }

            private static void Write(IntPtr address, byte[] bytes)
            {
                if (!VirtualProtect(address, (UIntPtr)bytes.Length, 0x40, out uint oldProtect))
                    throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
                try
                {
                    Marshal.Copy(bytes, 0, address, bytes.Length);
                    FlushInstructionCache(System.Diagnostics.Process.GetCurrentProcess().Handle, address, (UIntPtr)bytes.Length);
                }
                finally { VirtualProtect(address, (UIntPtr)bytes.Length, oldProtect, out _); }
            }

            public void Dispose()
            {
                for (int i = originals.Count - 1; i >= 0; i--)
                    Write(IntPtr.Add(imageBase, originals[i].Key), originals[i].Value);
                originals.Clear();
                transaction.Dispose(); region.Dispose();
            }

            [DllImport("kernel32.dll", SetLastError = true)]
            private static extern bool VirtualProtect(IntPtr address, UIntPtr size, uint newProtect, out uint oldProtect);
            [DllImport("kernel32.dll", SetLastError = true)]
            private static extern bool FlushInstructionCache(IntPtr process, IntPtr address, UIntPtr size);
        }
    }
}
