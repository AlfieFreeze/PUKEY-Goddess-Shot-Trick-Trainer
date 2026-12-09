using System.Buffers.Binary;
using System.Diagnostics;
using System.Text;

namespace PUKEYTrainer;

internal sealed class GameState
{
    public bool Attached { get; init; }
    public int Pid { get; init; }
    public bool WorldReady { get; init; }
    public bool InBattle { get; init; }
    public int Heartbeat { get; init; }

    public long WorldSettingsPtr { get; init; }
    public long MainGameSubsystemPtr { get; init; }
    public long MainGameAscPtr { get; init; }
    public bool IsSelectionPhaseActive { get; init; }
    public float AppliedTimeDilation { get; init; }

    public long PlayerProgressPtr { get; init; }
    public int Coin { get; init; }
    public int MaxCoin { get; init; } = 999;
    public int PlayerLevel { get; init; }
    public int RawTotalXP { get; init; }
    public int LP { get; init; }
    public int MaxLP { get; init; }
    public int BaseAlcoholMax { get; init; }
    public int EffectiveAlcoholMax { get; init; }

    public long PlayerDrinkerPtr { get; init; }
    public int PlayerAlcohol { get; init; }
    public int PlayerAlcoholMax { get; init; }

    public long OpponentDrinkerPtr { get; init; }
    public int OpponentAlcohol { get; init; }
    public int OpponentAlcoholMax { get; init; }
    public int PendingDrinkQueueCount { get; init; }
}

internal static class UiLang
{
    public static bool IsEnglish { get; set; }
    public static string T(string zh, string en) => IsEnglish ? en : zh;
}

internal sealed class DrinkEntry
{
    public int DrinkId { get; init; }
    public long AssetPtr { get; init; }
    public string Name { get; init; } = string.Empty;
    public int Alcohol { get; init; }
    public bool Unlocked { get; init; }
    public override string ToString()
    {
        string locked = Unlocked ? "" : (UiLang.IsEnglish ? " [Locked]" : " [未解锁]");
        return $"[{DrinkId:D3}] {Name} ({Alcohol}°){locked}";
    }
}

internal sealed class SkillEntry
{
    public int SkillId { get; init; }
    public long AssetPtr { get; init; }
    public string Name { get; init; } = string.Empty;
    public int Rank { get; init; }
    public bool Unlocked { get; init; }
    public override string ToString() =>
        Unlocked
            ? $"[{SkillId:D3}] {Name}  [Rank {Math.Max(1, Rank)} / 3]"
            : $"[{SkillId:D3}] {Name}  {(UiLang.IsEnglish ? "[Locked]" : "[未解锁]")}";
}

internal sealed class TrainerEngine : IDisposable
{
    private const string TargetProcessName = "PUKEY_GODDESS_SHOT_TRICK-Win64-Shipping";
    private const int CaveSize = 0x3000;
    public const int GameMaxCoin = 999;
    public const int GameMaxLevel = 20;

    // Control block offsets relative to _caveBase (0x0000 .. 0x01FF)
    private const int OffCoinMode = 0x00;           // 0=Off, 1=Lock, 2=NoDec, 3=SpendInc(cap 999)
    private const int OffXpMult = 0x04;
    private const int OffPlayerAlcZero = 0x08;
    private const int OffOpponentAlcMult = 0x0C;
    private const int OffSuppressXpMult = 0x10;
    private const int OffCmdCode = 0x14;
    private const int OffCmdArg1 = 0x18;
    private const int OffCmdStatus = 0x1C;
    private const int OffCmdTargetPtr = 0x20;
    private const int OffStaticClassPlayerAddr = 0x28;
    private const int OffFnSetCoin = 0x30;
    private const int OffFnAddBattleXP = 0x38;
    private const int OffFnGetXPToNext = 0x40;
    private const int OffFnSetLP = 0x48;
    private const int OffFnSetAlcohol = 0x50;
    private const int OffFnTArrayDestroy = 0x58;
    private const int OffFnFMemoryFree = 0x60;
    private const int OffGlassXRay = 0x68;
    private const int OffCmdArg2 = 0x6C;
    private const int OffCmdArgPtr = 0x70;
    private const int OffFnDrinkerSetAlcMax = 0x78;
    private const int OffFnPPSetAlcMax = 0x80;
    private const int OffFnSetSkillRank = 0x88;
    private const int OffFnAddSkillInternal = 0x90;
    private const int OffFnUnlockDrink = 0x98;
    private const int OffFnMakeDupDrink = 0xA0;
    private const int OffFnAddDrinkToHand = 0xA8;
    private const int OffFnFTextToString = 0xB0;
    private const int OffFnOpenToPlayer = 0xB8;
    private const int OffTagCoinFlipAddr = 0xC0;
    private const int OffSpeedMode = 0xC8;          // 0=Off, 1=SmartDrinkPhase, 2=Global
    private const int OffSpeedValue = 0xCC;         // float
    private const int OffWorldSettingsPtr = 0xD0;   // uint64
    private const int OffMainGameAscPtr = 0xD8;     // uint64
    private const int OffLastPhaseActive = 0xE0;    // int32 (1=PlayerSelecting, 0=Drink/Anim)
    private const int OffLastAppliedSpeed = 0xE4;   // float
    private const int OffOutStrLen = 0xE8;          // int32
    private const int OffFloatOne = 0xEC;           // float constant 1.0f
    private const int OffOutStrBuf = 0xF0;          // 256 bytes UTF-16LE (up to 127 chars)
    private const int OffDrinkQueueHead = 0x200;    // int32 FIFO head
    private const int OffDrinkQueueTail = 0x204;    // int32 FIFO tail
    private const int OffDrinkQueueData = 0x208;    // 16 * uint64 DrinkAsset* (0x208..0x287)
    private const int OffCurrentPhaseTagIdx = 0x288;// int32 (-1=Drink/Anim, 0..5=Wait/Select)

    private IntPtr _hProcess = IntPtr.Zero;
    private int _pid;
    private long _moduleBase;
    private int _moduleSize;
    private long _caveBase;
    private long _lastWorldSettingsPtr;

    // Resolved absolute addresses
    private long _addrTickHook;
    private long _addrSetCoinHook;
    private long _addrSetCoinFn;
    private long _addrSetLPFn;
    private long _addrDecreaseLPPatch;
    private long _addrAddBattleXPFn;
    private long _addrAddBattleXPHook;
    private long _addrGetXPToNextFn;
    private long _addrDrinkHook;
    private long _addrAddAlcoholHook;
    private long _addrSetAlcoholFn;
    private long _addrDrinkerSetAlcMaxFn;
    private long _addrPPSetAlcMaxFn;
    private long _addrSkillConsumePatch;
    private long _addrCanUseTrickPatch;
    private long _addrCanUseTrickEpilogue;
    private long _addrTrickCoinCostFn;
    private long _addrTrickOveruseFn;
    private long _addrTArrayDestroyFn;
    private long _addrFMemoryFreeFn;
    private long _addrSetSkillRankFn;
    private long _addrAddSkillInternalFn;
    private long _addrUnlockDrinkFn;
    private long _addrMakeDupDrinkFn;
    private long _addrAddDrinkToHandFn;
    private long _addrFTextToStringFn;
    private long _addrCloseFromPlayerHook;
    private long _addrOpenToPlayerFn;
    private long _addrPickDrinkHook;

    private long _addrGEnginePtr;
    private long _addrStaticClassPlayerProgressPtr;
    private long _addrStaticClassMainGamePtr;
    private long _addrStaticClassPlayerPtr;
    private long _addrTagCoinFlip;

    private readonly Dictionary<long, byte[]> _originalBytes = new();
    private readonly Dictionary<long, string> _nameCache = new();

    public bool IsAttached => _hProcess != IntPtr.Zero && IsProcessAlive();
    public int Pid => _pid;
    public string LastError { get; private set; } = string.Empty;

    public static string SaveDirectoryPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PUKEY_GODDESS_SHOT_TRICK", "Saved", "SaveGames");

    public bool TryAttach(out string statusMessage)
    {
        if (IsAttached)
        {
            statusMessage = UiLang.T($"已附加进程 PID {_pid}", $"Attached to PID {_pid}");
            return true;
        }

        Detach();

        var procs = Process.GetProcessesByName(TargetProcessName);
        if (procs.Length == 0)
        {
            statusMessage = UiLang.T(
                "等待游戏启动 (PUKEY_GODDESS_SHOT_TRICK-Win64-Shipping.exe)...",
                "Waiting for game (PUKEY_GODDESS_SHOT_TRICK-Win64-Shipping.exe)...");
            return false;
        }

        var proc = procs[0];
        try
        {
            // Never attach or patch memory while the game is still booting / loading Steam / initializing UE5!
            if (proc.HasExited)
            {
                statusMessage = UiLang.T(
                    "等待游戏启动 (PUKEY_GODDESS_SHOT_TRICK-Win64-Shipping.exe)...",
                    "Waiting for game (PUKEY_GODDESS_SHOT_TRICK-Win64-Shipping.exe)...");
                return false;
            }
            if (proc.MainWindowHandle == IntPtr.Zero)
            {
                statusMessage = UiLang.T(
                    "检测到游戏启动中，等待游戏窗口就绪...",
                    "Game starting, waiting for main window...");
                LastError = string.Empty;
                return false;
            }
            try
            {
                if ((DateTime.UtcNow - proc.StartTime.ToUniversalTime()).TotalSeconds < 2.5)
                {
                    statusMessage = UiLang.T(
                        "检测到游戏启动中，等待引擎稳定...",
                        "Game starting, waiting for engine to stabilize...");
                    LastError = string.Empty;
                    return false;
                }
            }
            catch { }

            _pid = proc.Id;
            var mainMod = proc.MainModule;
            if (mainMod == null)
            {
                statusMessage = UiLang.T(
                    "无法读取游戏主模块，请尝试以管理员身份运行修改器。",
                    "Cannot read main game module. Try running as Administrator.");
                return false;
            }
            _moduleBase = mainMod.BaseAddress.ToInt64();
            _moduleSize = mainMod.ModuleMemorySize;
        }
        catch (Exception ex)
        {
            statusMessage = UiLang.T(
                $"无法访问进程模块 ({ex.Message})，请右键以管理员身份运行。",
                $"Cannot access process module ({ex.Message}). Run as Administrator.");
            return false;
        }

        _hProcess = NativeMethods.OpenProcess(NativeMethods.PROCESS_ALL_ACCESS_MEM, false, _pid);
        if (_hProcess == IntPtr.Zero)
        {
            int err = System.Runtime.InteropServices.Marshal.GetLastWin32Error();
            statusMessage = UiLang.T(
                $"OpenProcess 失败 (错误 {err})，请以管理员身份运行。",
                $"OpenProcess failed (error {err}). Please run as Administrator.");
            return false;
        }

        try
        {
            if (!ScanAndResolveAll(out string scanErr))
            {
                Detach();
                statusMessage = UiLang.T($"特征码校验失败: {scanErr}", $"AOB signature check failed: {scanErr}");
                LastError = statusMessage;
                return false;
            }

            // Read-only readiness gate: wait until GEngine and WorldList are live before patching .text!
            long gEngine = ReadInt64(_addrGEnginePtr);
            int worldNum = IsValidPtr(gEngine) ? ReadInt32(gEngine + 0x12B8) : 0;
            if (!IsValidPtr(gEngine) || worldNum <= 0 || worldNum > 16)
            {
                Detach();
                statusMessage = UiLang.T(
                    "检测到游戏窗口，等待 UE5 引擎初始化完成...",
                    "Game window detected, waiting for UE5 engine initialization...");
                LastError = string.Empty;
                return false;
            }

            if (!AllocateAndInstallCaves(out string caveErr))
            {
                Detach();
                statusMessage = UiLang.T($"安装内存引擎失败: {caveErr}", $"Failed to install memory caves: {caveErr}");
                LastError = statusMessage;
                return false;
            }

            statusMessage = UiLang.T(
                $"已附加 PID {_pid} · 28 项特征码全部校验通过",
                $"Attached PID {_pid} · All 28 AOB signatures verified");
            LastError = string.Empty;
            return true;
        }
        catch (Exception ex)
        {
            Detach();
            statusMessage = UiLang.T($"初始化异常: {ex.Message}", $"Initialization error: {ex.Message}");
            LastError = statusMessage;
            return false;
        }
    }

    public void Detach()
    {
        if (_hProcess != IntPtr.Zero)
        {
            if (IsProcessAlive())
            {
                // Restore TimeDilation to 1.0f cleanly before removing Tick hook
                if (_caveBase != 0)
                {
                    try
                    {
                        WriteInt32(_caveBase + OffSpeedMode, 0);
                        WriteInt32(_caveBase + OffGlassXRay, 0);
                        WriteInt32(_caveBase + OffDrinkQueueHead, 0);
                        WriteInt32(_caveBase + OffDrinkQueueTail, 0);
                        Thread.Sleep(35);
                    }
                    catch { }
                }

                foreach (var kv in _originalBytes)
                {
                    try { WriteProtectedBytes(kv.Key, kv.Value); } catch { }
                }
                if (_caveBase != 0)
                {
                    try
                    {
                        Thread.Sleep(25);
                        NativeMethods.VirtualFreeEx(_hProcess, new IntPtr(_caveBase), UIntPtr.Zero, NativeMethods.MEM_RELEASE);
                    }
                    catch { }
                }
            }
            NativeMethods.CloseHandle(_hProcess);
            _hProcess = IntPtr.Zero;
        }
        _originalBytes.Clear();
        _nameCache.Clear();
        _caveBase = 0;
        _lastWorldSettingsPtr = 0;
        _pid = 0;
        _moduleBase = 0;
        _moduleSize = 0;
    }

    private bool IsProcessAlive()
    {
        if (_pid == 0) return false;
        try
        {
            using var p = Process.GetProcessById(_pid);
            return !p.HasExited;
        }
        catch { return false; }
    }

    private bool ScanAndResolveAll(out string error)
    {
        byte[] hdr = new byte[0x1000];
        if (!ReadBytes(_moduleBase, hdr)) { error = "无法读取 PE 头部"; return false; }

        int peOff = BinaryPrimitives.ReadInt32LittleEndian(hdr.AsSpan(0x3C, 4));
        int numSec = BinaryPrimitives.ReadUInt16LittleEndian(hdr.AsSpan(peOff + 6, 2));
        int optSize = BinaryPrimitives.ReadUInt16LittleEndian(hdr.AsSpan(peOff + 20, 2));
        int secOff = peOff + 24 + optSize;

        int textRva = 0, textSize = 0;
        for (int i = 0; i < numSec; i++)
        {
            int o = secOff + i * 40;
            string name = Encoding.ASCII.GetString(hdr, o, 8).TrimEnd('\0');
            if (name == ".text")
            {
                textSize = BinaryPrimitives.ReadInt32LittleEndian(hdr.AsSpan(o + 8, 4));
                textRva = BinaryPrimitives.ReadInt32LittleEndian(hdr.AsSpan(o + 12, 4));
                break;
            }
        }
        if (textRva == 0 || textSize <= 0) { error = "未找到 .text 代码段"; return false; }

        byte[] textBuf = new byte[textSize];
        const int chunkSize = 4 * 1024 * 1024;
        for (int off = 0; off < textSize; off += chunkSize)
        {
            int len = Math.Min(chunkSize, textSize - off);
            byte[] tmp = new byte[len];
            if (!ReadBytes(_moduleBase + textRva + off, tmp))
            {
                error = $"读取 .text 失败 @ +0x{off:X}";
                return false;
            }
            Buffer.BlockCopy(tmp, 0, textBuf, off, len);
        }

        long textBase = _moduleBase + textRva;

        long FindUnique(string name, string pattern)
        {
            int idx = FindPatternUnique(textBuf, pattern, out int count);
            if (idx < 0)
                throw new InvalidOperationException($"{name} 匹配数量={count} (预期 1)");
            return textBase + idx;
        }

        long ResolveRel32(long instrFieldAddr)
        {
            int rel = ReadInt32(instrFieldAddr);
            return instrFieldAddr + 4 + rel;
        }

        try
        {
            // Core v1 AOBs (16)
            _addrTickHook = FindUnique("UGameEngine::Tick",
                "40 55 53 57 41 54 41 56 48 8D 6C 24 C9 48 81 EC E0 00 00 00 0F 29 B4 24 C0 00 00 00");

            long setCoinInternal = FindUnique("SetCoinInternal",
                "8B B1 38 02 00 00 3B D0 0F 4C C2 33 FF 85 C0 0F 4F F8 3B F7 0F 84 ?? ?? ?? ?? 89 B9 38 02 00 00");
            _addrSetCoinHook = setCoinInternal + 11;

            _addrSetCoinFn = FindUnique("SetCoin",
                "41 B0 01 E9 08 00 00 00 CC CC CC CC CC CC CC CC 48 89 5C 24 20 56 57 41 56 48 83 EC 20 48 8B 81 D0 02 00 00");

            _addrSetLPFn = FindUnique("SetLP",
                "40 53 48 83 EC 20 8B 81 48 02 00 00 48 8B D9 3B D0 0F 4C C2 33 C9 85 C0 0F 4F C8 8B 83 44 02 00 00");

            long decLP = FindUnique("DecreaseLP",
                "8B 91 44 02 00 00 FF CA C6 81 99 01 00 00 00 E9");
            _addrDecreaseLPPatch = decLP + 6;

            _addrAddBattleXPFn = FindUnique("AddBattleXP",
                "4C 8B DC 55 56 57 48 83 EC 60 8B 81 58 02 00 00 33 ED 45 85 C0 89 A9 58 02 00 00");

            _addrAddBattleXPHook = FindUnique("AddBattleXP_Hook",
                "48 63 91 50 02 00 00 49 89 5B 10 49 63 C0 48 03 D0 4D 89 63 E0 B8 FF FF FF 7F");

            _addrGetXPToNextFn = FindUnique("GetXPToNextLevel",
                "48 89 5C 24 20 55 48 83 EC 20 48 83 B9 D8 02 00 00 00 48 8B D9 75 0F 33 ED");

            _addrDrinkHook = FindUnique("Drinker::Drink",
                "8B 86 24 01 00 00 89 86 28 01 00 00 42 8D 0C 28 41 8B C6 85 C9 0F 4F C1 8B 8E 2C 01 00 00 89 86 24 01 00 00");

            _addrAddAlcoholHook = FindUnique("Drinker::AddCurrentAlcohol",
                "48 89 5C 24 08 57 48 83 EC 20 8B FA 48 8B D9 85 D2 7E 15 01 91 9C 01 00 00");

            _addrSetAlcoholFn = FindUnique("Drinker::SetCurrentAlcohol",
                "40 53 48 83 EC 20 8B 81 24 01 00 00 48 8B D9 89 81 28 01 00 00 33 C0 85 D2 0F 4F C2 89 81 24 01 00 00");

            _addrSkillConsumePatch = FindUnique("SkillItemConsume",
                "FF 88 A4 00 00 00 48 8B 41 68 83 B8 A4 00 00 00 00 0F 8F");

            _addrCanUseTrickPatch = FindUnique("MainGame::CanUseTrick",
                "80 BA 30 01 00 00 00 74 0B 41 C6 00 07 32 C0 E9 ?? ?? ?? ?? 80 BA A2 00 00 00 00 74 22");
            _addrCanUseTrickEpilogue = ResolveRel32(_addrCanUseTrickPatch + 0xF + 1);

            _addrTrickCoinCostFn = FindUnique("GetTrickUseCoinCost",
                "40 53 48 83 EC 20 48 8B D9 E8 ?? ?? ?? ?? 48 85 C0 74 0F 48 8B C8 E8 ?? ?? ?? ?? F3 0F 10 50 1C EB 08");

            _addrTrickOveruseFn = FindUnique("IsTrickOveruseSelfDestructPending",
                "48 89 5C 24 08 48 89 74 24 10 57 48 83 EC 20 48 8B D1 48 8B 0D ?? ?? ?? ?? 48 85 C9 0F 84 F1 00 00 00");

            long playerCheckRef = FindUnique("Drinker::PlayerCheck",
                "48 8B B9 A8 00 00 00 8B F2 48 8B D9 48 85 FF 74 5F 33 C9 E8");

            // New v2 AOBs (11)
            _addrDrinkerSetAlcMaxFn = FindUnique("Drinker::SetAlcoholMax",
                "40 53 48 83 EC 20 33 C0 48 8B D9 85 D2 0F 48 D0 89 91 2C 01 00 00 85 D2 7E 20");

            _addrPPSetAlcMaxFn = FindUnique("PP::SetAlcoholMax",
                "40 53 48 83 EC 20 48 8B 81 D0 02 00 00 48 8B D9 48 85 C0 74 08 8B 80 D8 00 00 00");

            _addrSetSkillRankFn = FindUnique("PP::SetSkillRank",
                "85 D2 0F 84 50 01 00 00 89 54 24 10 53 57 48 83 EC 48 B8 03 00 00 00 48 63 DA");

            _addrAddSkillInternalFn = FindUnique("PP::AddSkillInternal",
                "48 85 D2 0F 84 2A 01 00 00 48 89 5C 24 18 48 89 6C 24 20 56 48 83 EC 20 48 89 7C 24 30 41 0F B6 E8");

            _addrUnlockDrinkFn = FindUnique("PP::UnlockDrink",
                "48 89 5C 24 08 57 48 83 EC 20 48 8B D9 E8 ?? ?? ?? ?? 48 8B F8 48 85 C0 74 43 B2 01 48 8B CB E8 ?? ?? ?? ?? 80 BB 1A 04 00 00 00");

            _addrMakeDupDrinkFn = FindUnique("MG::MakeDupDrink",
                "48 89 5C 24 08 48 89 74 24 18 57 48 83 EC 20 48 8B FA 48 8B F1 48 85 D2 0F 84 B1 00 00 00");

            _addrAddDrinkToHandFn = FindUnique("MG::AddDrinkToHand",
                "48 89 5C 24 10 48 89 74 24 18 57 48 83 EC 20 80 3D ?? ?? ?? ?? 00 48 8B DA 48 8B F1 74 0D 48 85 D2 74 08 48 8B CA E8 ?? ?? ?? ?? 8B 86 F8 01 00 00");

            long glassBoardCloseLoop = FindUnique("GlassBoard::CloseLoop",
                "48 81 C1 48 01 00 00 48 8B 01 FF 50 18 84 C0 75 49 49 8B BD 10 03 00 00 49 63 85 18 03 00 00");
            _addrCloseFromPlayerHook = ResolveRel32(glassBoardCloseLoop + 0x4C + 1);

            _addrOpenToPlayerFn = FindUnique("Glass::OpenToPlayer",
                "48 89 5C 24 08 48 89 6C 24 10 48 89 74 24 18 57 48 83 EC 30 0F B6 F2 49 8B F8 48 8B 15 ?? ?? ?? ?? 48 8B D9 E8");

            _addrFTextToStringFn = FindUnique("FText::ToString",
                "40 53 48 83 EC 20 48 8B D9 E8 ?? ?? ?? ?? 48 8B 0B 48 8B 01 48 83 C4 20 5B 48 FF 60 28");

            long tagCoinFlipRef = FindUnique("Tag::CoinFlipRef",
                "48 8B 15 ?? ?? ?? ?? 48 8D 88 48 01 00 00 48 8B 01 FF 50 18 84 C0 74 62 48 8D 8B 04 01 00 00");
            _addrTagCoinFlip = ResolveRel32(tagCoinFlipRef + 3);

            _addrPickDrinkHook = FindUnique("MG::PickRandomDrink",
                "48 8B C4 55 53 48 8D 68 A1 48 81 EC F8 00 00 00 48 89 70 08 33 DB 4C 89 70 E0 0F B6 F2 4C 89 78 D8 4C 8B F1 4D 8B F8");

            // Dynamic RIP-relative resolution of globals & helpers
            _addrGEnginePtr = ResolveRel32(_addrTrickOveruseFn + 0x12 + 3);
            long scMainGameFn = ResolveRel32(_addrTrickOveruseFn + 0x38 + 1);
            _addrStaticClassMainGamePtr = ResolveRel32(scMainGameFn + 0xF + 3);

            long scPlayerProgFn = ResolveRel32(_addrSkillConsumePatch + 0x33 + 1);
            _addrStaticClassPlayerProgressPtr = ResolveRel32(scPlayerProgFn + 0xF + 3);

            long scPlayerFn = ResolveRel32(playerCheckRef + 0x13 + 1);
            _addrStaticClassPlayerPtr = ResolveRel32(scPlayerFn + 0xF + 3);

            _addrTArrayDestroyFn = ResolveRel32(_addrAddBattleXPFn + 0x238 + 1);
            long maxLvFn = ResolveRel32(_addrGetXPToNextFn + 0x30 + 1);
            _addrFMemoryFreeFn = ResolveRel32(maxLvFn + 0x4E + 1);

            error = string.Empty;
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private bool AllocateAndInstallCaves(out string error)
    {
        _caveBase = AllocateNearModule(CaveSize);
        if (_caveBase == 0)
        {
            error = "无法在游戏模块 ±1.5GB 范围内分配代码洞内存";
            return false;
        }

        byte[] ctrl = new byte[0x400];
        BinaryPrimitives.WriteInt32LittleEndian(ctrl.AsSpan(OffCoinMode), 0);
        BinaryPrimitives.WriteInt32LittleEndian(ctrl.AsSpan(OffXpMult), 1);
        BinaryPrimitives.WriteInt32LittleEndian(ctrl.AsSpan(OffPlayerAlcZero), 0);
        BinaryPrimitives.WriteInt32LittleEndian(ctrl.AsSpan(OffOpponentAlcMult), 1);
        BinaryPrimitives.WriteInt32LittleEndian(ctrl.AsSpan(OffSuppressXpMult), 0);
        BinaryPrimitives.WriteInt32LittleEndian(ctrl.AsSpan(OffCmdCode), 0);
        BinaryPrimitives.WriteInt32LittleEndian(ctrl.AsSpan(OffGlassXRay), 0);
        BinaryPrimitives.WriteInt32LittleEndian(ctrl.AsSpan(OffSpeedMode), 0);
        BinaryPrimitives.WriteSingleLittleEndian(ctrl.AsSpan(OffSpeedValue), 2.5f);
        BinaryPrimitives.WriteSingleLittleEndian(ctrl.AsSpan(OffLastAppliedSpeed), 1.0f);
        BinaryPrimitives.WriteSingleLittleEndian(ctrl.AsSpan(OffFloatOne), 1.0f);
        BinaryPrimitives.WriteInt32LittleEndian(ctrl.AsSpan(OffDrinkQueueHead), 0);
        BinaryPrimitives.WriteInt32LittleEndian(ctrl.AsSpan(OffDrinkQueueTail), 0);
        BinaryPrimitives.WriteInt32LittleEndian(ctrl.AsSpan(OffCurrentPhaseTagIdx), -1);

        BinaryPrimitives.WriteInt64LittleEndian(ctrl.AsSpan(OffStaticClassPlayerAddr), _addrStaticClassPlayerPtr);
        BinaryPrimitives.WriteInt64LittleEndian(ctrl.AsSpan(OffFnSetCoin), _addrSetCoinFn);
        BinaryPrimitives.WriteInt64LittleEndian(ctrl.AsSpan(OffFnAddBattleXP), _addrAddBattleXPFn);
        BinaryPrimitives.WriteInt64LittleEndian(ctrl.AsSpan(OffFnGetXPToNext), _addrGetXPToNextFn);
        BinaryPrimitives.WriteInt64LittleEndian(ctrl.AsSpan(OffFnSetLP), _addrSetLPFn);
        BinaryPrimitives.WriteInt64LittleEndian(ctrl.AsSpan(OffFnSetAlcohol), _addrSetAlcoholFn);
        BinaryPrimitives.WriteInt64LittleEndian(ctrl.AsSpan(OffFnTArrayDestroy), _addrTArrayDestroyFn);
        BinaryPrimitives.WriteInt64LittleEndian(ctrl.AsSpan(OffFnFMemoryFree), _addrFMemoryFreeFn);
        BinaryPrimitives.WriteInt64LittleEndian(ctrl.AsSpan(OffFnDrinkerSetAlcMax), _addrDrinkerSetAlcMaxFn);
        BinaryPrimitives.WriteInt64LittleEndian(ctrl.AsSpan(OffFnPPSetAlcMax), _addrPPSetAlcMaxFn);
        BinaryPrimitives.WriteInt64LittleEndian(ctrl.AsSpan(OffFnSetSkillRank), _addrSetSkillRankFn);
        BinaryPrimitives.WriteInt64LittleEndian(ctrl.AsSpan(OffFnAddSkillInternal), _addrAddSkillInternalFn);
        BinaryPrimitives.WriteInt64LittleEndian(ctrl.AsSpan(OffFnUnlockDrink), _addrUnlockDrinkFn);
        BinaryPrimitives.WriteInt64LittleEndian(ctrl.AsSpan(OffFnMakeDupDrink), _addrMakeDupDrinkFn);
        BinaryPrimitives.WriteInt64LittleEndian(ctrl.AsSpan(OffFnAddDrinkToHand), _addrAddDrinkToHandFn);
        BinaryPrimitives.WriteInt64LittleEndian(ctrl.AsSpan(OffFnFTextToString), _addrFTextToStringFn);
        BinaryPrimitives.WriteInt64LittleEndian(ctrl.AsSpan(OffFnOpenToPlayer), _addrOpenToPlayerFn);
        BinaryPrimitives.WriteInt64LittleEndian(ctrl.AsSpan(OffTagCoinFlipAddr), _addrTagCoinFlip);
        WriteBytes(_caveBase, ctrl);

        long cave1 = _caveBase + 0x0400;
        long cave2 = _caveBase + 0x0500;
        long cave3 = _caveBase + 0x0600;
        long cave4 = _caveBase + 0x0780;
        long cave6 = _caveBase + 0x0900;
        long cave7 = _caveBase + 0x0980;
        long cave5 = _caveBase + 0x0B00;

        WriteBytes(cave1, BuildCoinCave(cave1, _caveBase, _addrSetCoinHook + 7));
        WriteBytes(cave2, BuildXpCave(cave2, _caveBase, _addrAddBattleXPHook + 7));
        WriteBytes(cave3, BuildDrinkCave(cave3, _caveBase, _addrDrinkHook + 12));
        WriteBytes(cave4, BuildAddAlcoholCave(cave4, _caveBase, _addrAddAlcoholHook + 5));
        WriteBytes(cave6, BuildGlassXRayCave(cave6, _caveBase, _addrCloseFromPlayerHook + 5));
        WriteBytes(cave7, BuildPickDrinkCave(cave7, _caveBase, _addrPickDrinkHook + 5));
        WriteBytes(cave5, BuildTickMailboxCave(cave5, _caveBase, _addrTickHook + 6));
        NativeMethods.FlushInstructionCache(_hProcess, new IntPtr(_caveBase), new UIntPtr(CaveSize));

        InstallJumpHook(_addrSetCoinHook, 7, cave1);
        InstallJumpHook(_addrAddBattleXPHook, 7, cave2);
        InstallJumpHook(_addrDrinkHook, 12, cave3);
        InstallJumpHook(_addrAddAlcoholHook, 5, cave4);
        InstallJumpHook(_addrCloseFromPlayerHook, 5, cave6);
        InstallJumpHook(_addrPickDrinkHook, 5, cave7);
        InstallJumpHook(_addrTickHook, 6, cave5);

        error = string.Empty;
        return true;
    }

    internal static byte[] BuildCoinCave(long caveAddr, long ctrlBase, long returnAddr)
    {
        var a = new AsmBuilder(caveAddr);
        // Stolen 7 bytes: xor edi, edi; test eax, eax; cmovg edi, eax
        a.Emit(0x33, 0xFF, 0x85, 0xC0, 0x0F, 0x4F, 0xF8);
        a.MovEaxRip(ctrlBase + OffCoinMode);
        a.Emit(0x85, 0xC0); // test eax, eax
        a.Jz("done");
        a.Emit(0x83, 0xF8, 0x01); // cmp eax, 1 (Lock Coin: never change on spend OR gain)
        a.Je("keep_old");
        a.Emit(0x39, 0xF7); // cmp edi, esi (NewCoin vs OldCoin)
        a.Jge("done");      // gaining coin -> allow normally
        a.Emit(0x83, 0xF8, 0x02); // cmp eax, 2 (No Decrease)
        a.Je("keep_old");
        // Mode 3: Spend Increases (capped to 999 = 0x3E7)
        a.Emit(0x89, 0xF0); // mov eax, esi
        a.Emit(0x29, 0xF8); // sub eax, edi
        a.Emit(0x01, 0xF0); // add eax, esi
        a.Jo("clamp_max");
        a.Emit(0x3D, 0xE7, 0x03, 0x00, 0x00); // cmp eax, 999
        a.Jle("set_edi");
        a.Mark("clamp_max");
        a.Emit(0xB8, 0xE7, 0x03, 0x00, 0x00); // mov eax, 999
        a.Mark("set_edi");
        a.Emit(0x89, 0xC7); // mov edi, eax
        a.Jmp("done");
        a.Mark("keep_old");
        a.Emit(0x89, 0xF7); // mov edi, esi
        a.Mark("done");
        a.JmpAbs(returnAddr);
        return a.Build();
    }

    internal static byte[] BuildXpCave(long caveAddr, long ctrlBase, long returnAddr)
    {
        var a = new AsmBuilder(caveAddr);
        a.CmpRipDwordImm8(ctrlBase + OffSuppressXpMult, 0);
        a.Jne("done");
        a.MovEaxRip(ctrlBase + OffXpMult);
        a.Emit(0x83, 0xF8, 0x01);
        a.Jle("done");
        a.Emit(0x49, 0x63, 0xD0);       // movsxd rdx, r8d
        a.Emit(0x48, 0x98);             // cdqe
        a.Emit(0x48, 0x0F, 0xAF, 0xD0); // imul rdx, rax
        a.Emit(0xB8, 0xFF, 0xFF, 0xFF, 0x3F);
        a.Emit(0x48, 0x39, 0xC2);
        a.Emit(0x48, 0x0F, 0x4F, 0xD0);
        a.Emit(0x41, 0x89, 0xD0);       // mov r8d, edx
        a.Mark("done");
        a.Emit(0x48, 0x63, 0x91, 0x50, 0x02, 0x00, 0x00);
        a.JmpAbs(returnAddr);
        return a.Build();
    }

    internal static byte[] BuildDrinkCave(long caveAddr, long ctrlBase, long returnAddr)
    {
        var a = new AsmBuilder(caveAddr);
        a.Emit(0x52); // push rdx
        a.Emit(0x48, 0x8B, 0x8E, 0xA8, 0x00, 0x00, 0x00);
        a.Emit(0x48, 0x85, 0xC9); a.Jz("not_player");
        a.MovRaxRip(ctrlBase + OffStaticClassPlayerAddr);
        a.Emit(0x48, 0x85, 0xC0); a.Jz("not_player");
        a.Emit(0x48, 0x8B, 0x00);
        a.Emit(0x48, 0x85, 0xC0); a.Jz("not_player");
        a.Emit(0x48, 0x8B, 0x51, 0x10);
        a.Emit(0x48, 0x85, 0xD2); a.Jz("not_player");
        a.Emit(0x48, 0x63, 0x48, 0x38);
        a.Emit(0x3B, 0x4A, 0x38); a.Jg("not_player");
        a.Emit(0x48, 0x8B, 0x52, 0x30);
        a.Emit(0x48, 0x83, 0xC0, 0x30);
        a.Emit(0x48, 0x39, 0x04, 0xCA); a.Jne("not_player");

        a.CmpRipDwordImm8(ctrlBase + OffPlayerAlcZero, 0);
        a.Je("done");
        a.Emit(0x45, 0x31, 0xED);
        a.Emit(0xC7, 0x86, 0x24, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00);
        a.Jmp("done");

        a.Mark("not_player");
        a.Emit(0x45, 0x85, 0xED); a.Jle("done");
        a.MovEaxRip(ctrlBase + OffOpponentAlcMult);
        a.Emit(0x83, 0xF8, 0x01); a.Jle("done");
        a.Emit(0x44, 0x0F, 0xAF, 0xE8);
        a.Emit(0x41, 0x81, 0xFD, 0x9F, 0x86, 0x01, 0x00);
        a.Jle("done");
        a.Emit(0x41, 0xBD, 0x9F, 0x86, 0x01, 0x00);

        a.Mark("done");
        a.Emit(0x5A); // pop rdx
        a.Emit(0x8B, 0x86, 0x24, 0x01, 0x00, 0x00, 0x89, 0x86, 0x28, 0x01, 0x00, 0x00);
        a.JmpAbs(returnAddr);
        return a.Build();
    }

    internal static byte[] BuildAddAlcoholCave(long caveAddr, long ctrlBase, long returnAddr)
    {
        var a = new AsmBuilder(caveAddr);
        a.Emit(0x4C, 0x8B, 0x81, 0xA8, 0x00, 0x00, 0x00);
        a.Emit(0x4D, 0x85, 0xC0); a.Jz("not_player");
        a.MovRaxRip(ctrlBase + OffStaticClassPlayerAddr);
        a.Emit(0x48, 0x85, 0xC0); a.Jz("not_player");
        a.Emit(0x48, 0x8B, 0x00);
        a.Emit(0x48, 0x85, 0xC0); a.Jz("not_player");
        a.Emit(0x4D, 0x8B, 0x48, 0x10);
        a.Emit(0x4D, 0x85, 0xC9); a.Jz("not_player");
        a.Emit(0x4C, 0x63, 0x40, 0x38);
        a.Emit(0x45, 0x3B, 0x41, 0x38); a.Jg("not_player");
        a.Emit(0x4D, 0x8B, 0x49, 0x30);
        a.Emit(0x48, 0x83, 0xC0, 0x30);
        a.Emit(0x4B, 0x39, 0x04, 0xC1); a.Jne("not_player");

        a.CmpRipDwordImm8(ctrlBase + OffPlayerAlcZero, 0);
        a.Je("done");
        a.Emit(0x85, 0xD2); a.Jle("done");
        a.Emit(0x31, 0xD2);
        a.Emit(0xC7, 0x81, 0x24, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00);
        a.Jmp("done");

        a.Mark("not_player");
        a.Emit(0x85, 0xD2); a.Jle("done");
        a.MovEaxRip(ctrlBase + OffOpponentAlcMult);
        a.Emit(0x83, 0xF8, 0x01); a.Jle("done");
        a.Emit(0x0F, 0xAF, 0xD0);
        a.Emit(0x81, 0xFA, 0x9F, 0x86, 0x01, 0x00);
        a.Jle("done");
        a.Emit(0xBA, 0x9F, 0x86, 0x01, 0x00);

        a.Mark("done");
        a.Emit(0x48, 0x89, 0x5C, 0x24, 0x08);
        a.JmpAbs(returnAddr);
        return a.Build();
    }

    internal static byte[] BuildGlassXRayCave(long caveAddr, long ctrlBase, long returnAddr)
    {
        var a = new AsmBuilder(caveAddr);
        a.CmpRipDwordImm8(ctrlBase + OffGlassXRay, 0);
        a.Je("orig");
        a.Emit(0x48, 0x85, 0xC9); // test rcx, rcx
        a.Jz("orig");
        a.Emit(0x31, 0xD2);       // xor edx, edx (bArg1 = false)
        a.Emit(0x45, 0x31, 0xC0); // xor r8d, r8d (arg2 = null)
        a.JmpRipPtr(ctrlBase + OffFnOpenToPlayer);

        a.Mark("orig");
        // Stolen 5 bytes of CloseFromPlayer (0x4D17340): mov [rsp+8], rbx
        a.Emit(0x48, 0x89, 0x5C, 0x24, 0x08);
        a.JmpAbs(returnAddr);
        return a.Build();
    }

    internal static byte[] BuildPickDrinkCave(long caveAddr, long ctrlBase, long returnAddr)
    {
        var a = new AsmBuilder(caveAddr);
        // Hook on MG::PickRandomDrink (0x4DEC930) called by SetupDrinkDeck on round start & 「更改」 reroll!
        a.MovEaxRip(ctrlBase + OffDrinkQueueHead);
        a.CmpEaxRip(ctrlBase + OffDrinkQueueTail);
        a.Je("orig");

        // Pop next template DrinkAsset* = Queue[Head & 15], Head++, return directly in RAX!
        // Caller (SetupDrinkDeck) immediately clones it via MakeDuplicatedDrinkDataAsset and mounts it on the shelf.
        a.Emit(0x89, 0xC2);                   // mov edx, eax
        a.Emit(0xFF, 0xC0);                   // inc eax
        a.MovRipEax(ctrlBase + OffDrinkQueueHead);
        a.Emit(0x83, 0xE2, 0x0F);             // and edx, 15
        a.LeaR8Rip(ctrlBase + OffDrinkQueueData);
        a.Emit(0x49, 0x8B, 0x04, 0xD0);       // mov rax, qword ptr [r8 + rdx*8]
        a.Emit(0x48, 0x85, 0xC0);             // test rax, rax
        a.Jz("orig");
        a.Emit(0xC3);                         // ret

        a.Mark("orig");
        // Stolen 5 bytes of PickRandomDrink (0x4DEC930): mov rax, rsp; push rbp; push rbx
        a.Emit(0x48, 0x8B, 0xC4, 0x55, 0x53);
        a.JmpAbs(returnAddr);
        return a.Build();
    }

    internal static byte[] BuildTickMailboxCave(long caveAddr, long ctrlBase, long returnAddr)
    {
        var a = new AsmBuilder(caveAddr);
        a.IncRipDword(ctrlBase + OffCmdStatus);

        // Fast-path check: skip saving registers if CmdCode == 0 AND SpeedMode == 0 AND LastAppliedSpeed == 1.0f
        a.CmpRipDwordImm8(ctrlBase + OffCmdCode, 0);
        a.Jne("enter_work");
        a.CmpRipDwordImm8(ctrlBase + OffSpeedMode, 0);
        a.Jne("enter_work");
        a.MovEaxRip(ctrlBase + OffLastAppliedSpeed);
        a.Emit(0x3D, 0x00, 0x00, 0x80, 0x3F); // cmp eax, 1.0f (0x3F800000)
        a.Je("orig");

        a.Mark("enter_work");
        // Push 10 GPRs (rax, rcx, rdx, r8, r9, r10, r11, rbx, rsi, rdi) -> 80 bytes (rsp % 16 == 8)
        a.Emit(0x50, 0x51, 0x52, 0x41, 0x50, 0x41, 0x51, 0x41, 0x52, 0x41, 0x53, 0x53, 0x56, 0x57);
        // sub rsp, 0x98 -> 8 + 0x98 = 0xA0 -> rsp % 16 == 0!
        a.Emit(0x48, 0x81, 0xEC, 0x98, 0x00, 0x00, 0x00);
        // Save xmm0..xmm3
        a.Emit(0x0F, 0x29, 0x44, 0x24, 0x50);
        a.Emit(0x0F, 0x29, 0x4C, 0x24, 0x60);
        a.Emit(0x0F, 0x29, 0x54, 0x24, 0x70);
        a.Emit(0x0F, 0x29, 0x9C, 0x24, 0x80, 0x00, 0x00, 0x00);

        // === PART 1: Speed / Smart Drink-Phase TimeDilation Control ===
        a.MovRaxRip(ctrlBase + OffWorldSettingsPtr);
        a.Emit(0x48, 0x85, 0xC0); // test rax, rax
        a.Jz("check_cmd");

        a.MovEaxRip(ctrlBase + OffSpeedMode);
        a.Emit(0x85, 0xC0); // 0 = Off -> desired = 1.0f
        a.Jz("speed_normal");
        a.Emit(0x83, 0xF8, 0x02); // 2 = Global -> desired = SpeedValue
        a.Je("speed_fast");

        // Mode 1 = Smart Drink/Cheer Auto-Speed:
        // Only accelerate when MainGameASC != 0 AND NONE of the 5 player-decision tags is active!
        a.MovRaxRip(ctrlBase + OffMainGameAscPtr);
        a.Emit(0x48, 0x85, 0xC0);
        a.Jz("speed_normal"); // Not in battle -> 1.0f

        a.Emit(0x48, 0x89, 0xC3); // mov rbx, rax (MainGameASC)
        a.Emit(0x48, 0x81, 0xC3, 0x48, 0x01, 0x00, 0x00); // add rbx, 0x148 (IGameplayTagAssetInterface*)
        a.MovRaxRip(ctrlBase + OffTagCoinFlipAddr);
        a.Emit(0x48, 0x85, 0xC0);
        a.Jz("speed_normal");
        a.Emit(0x48, 0x89, 0xC6); // mov rsi, rax (&Tag_CoinFlip)
        a.Emit(0x31, 0xFF);       // xor edi, edi (loop idx 0..4)

        a.Mark("tag_loop");
        a.Emit(0x48, 0x89, 0xD9);             // mov rcx, rbx
        a.Emit(0x48, 0x8B, 0x14, 0xFE);       // mov rdx, qword ptr [rsi + rdi*8]
        a.Emit(0x48, 0x8B, 0x01);             // mov rax, [rcx]
        a.Emit(0xFF, 0x50, 0x18);             // call [rax + 0x18] (HasMatchingGameplayTag)
        a.Emit(0x84, 0xC0);                   // test al, al
        a.Jnz("phase_selecting");             // player is selecting -> 1.0f!
        a.Emit(0xFF, 0xC7);                   // inc edi
        a.Emit(0x83, 0xFF, 0x05);             // cmp edi, 5
        a.Jl("tag_loop");

        // Also check Camera.Mode.BeforeStart (Tag_CoinFlip + 0x48) so round intro never accelerates!
        a.Emit(0x48, 0x89, 0xD9);             // mov rcx, rbx
        a.Emit(0x48, 0x8B, 0x56, 0x48);       // mov rdx, qword ptr [rsi + 0x48]
        a.Emit(0x48, 0x8B, 0x01);             // mov rax, [rcx]
        a.Emit(0xFF, 0x50, 0x18);             // call [rax + 0x18]
        a.Emit(0x84, 0xC0);                   // test al, al
        a.Jnz("phase_selecting");

        // None of the 6 non-drinking tags active -> Drink/Cheer/Resolution phase -> Accelerate!
        a.MovRipDwordImm(ctrlBase + OffCurrentPhaseTagIdx, -1);
        a.MovRipDwordImm(ctrlBase + OffLastPhaseActive, 0);
        a.Jmp("speed_fast");

        a.Mark("phase_selecting");
        a.Emit(0x89, 0xF8);                   // mov eax, edi (0..4=StateTag, 5=BeforeStart)
        a.MovRipEax(ctrlBase + OffCurrentPhaseTagIdx);
        a.MovRipDwordImm(ctrlBase + OffLastPhaseActive, 1);

        a.Mark("speed_normal");
        a.MovssXmm1Rip(ctrlBase + OffFloatOne);
        a.Jmp("apply_speed");

        a.Mark("speed_fast");
        a.MovssXmm1Rip(ctrlBase + OffSpeedValue);

        a.Mark("apply_speed");
        a.UcomissXmm1Rip(ctrlBase + OffLastAppliedSpeed);
        a.Je("check_cmd"); // already applied, skip vcall!
        a.MovssRipXmm1(ctrlBase + OffLastAppliedSpeed);
        a.MovRcxRip(ctrlBase + OffWorldSettingsPtr);
        a.Emit(0x48, 0x85, 0xC9);
        a.Jz("check_cmd");
        a.Emit(0x48, 0x8B, 0x01);                         // mov rax, [rcx]
        a.Emit(0xFF, 0x90, 0x78, 0x07, 0x00, 0x00);       // call [rax + 0x778] (AWorldSettings::SetTimeDilation)

        // === PART 2: Game-Thread Mailbox Commands ===
        a.Mark("check_cmd");
        a.MovEaxRip(ctrlBase + OffCmdCode);
        a.Emit(0x85, 0xC0);
        a.Jz("restore");
        a.MovRipDwordImm(ctrlBase + OffCmdCode, 0);
        a.MovRcxRip(ctrlBase + OffCmdTargetPtr);
        a.Emit(0x48, 0x85, 0xC9);
        a.Jz("restore");

        a.Emit(0x83, 0xF8, 0x01); a.Je("cmd_coin");
        a.Emit(0x83, 0xF8, 0x02); a.Je("cmd_levelup");
        a.Emit(0x83, 0xF8, 0x03); a.Je("cmd_lp");
        a.Emit(0x83, 0xF8, 0x04); a.Je("cmd_alcohol");
        a.Emit(0x83, 0xF8, 0x05); a.Je("cmd_drinker_alcmax");
        a.Emit(0x83, 0xF8, 0x06); a.Je("cmd_pp_alcmax");
        a.Emit(0x83, 0xF8, 0x07); a.Je("cmd_skill_rank");
        a.Emit(0x83, 0xF8, 0x08); a.Je("cmd_add_skill");
        a.Emit(0x83, 0xF8, 0x09); a.Je("cmd_add_drink");
        a.Emit(0x83, 0xF8, 0x0A); a.Je("cmd_unlock_drink");
        a.Emit(0x83, 0xF8, 0x0B); a.Je("cmd_read_ftext");
        a.Jmp("restore");

        // Cmd 1: SetCoin(PP*, NewCoin)
        a.Mark("cmd_coin");
        a.MovEdxRip(ctrlBase + OffCmdArg1);
        a.CallRipPtr(ctrlBase + OffFnSetCoin);
        a.Jmp("restore");

        // Cmd 2: Instant Level Up (+1)
        a.Mark("cmd_levelup");
        a.Emit(0x48, 0x89, 0xCB);
        a.CallRipPtr(ctrlBase + OffFnGetXPToNext);
        a.Emit(0x85, 0xC0);
        a.Jle("restore");
        a.MovRipDwordImm(ctrlBase + OffSuppressXpMult, 1);
        a.Emit(0x48, 0xC7, 0x44, 0x24, 0x20, 0x00, 0x00, 0x00, 0x00);
        a.Emit(0x48, 0xC7, 0x44, 0x24, 0x28, 0x00, 0x00, 0x00, 0x00);
        a.Emit(0x48, 0x89, 0xD9);
        a.Emit(0x48, 0x8D, 0x54, 0x24, 0x20);
        a.Emit(0x41, 0x89, 0xC0);
        a.CallRipPtr(ctrlBase + OffFnAddBattleXP);
        a.MovRipDwordImm(ctrlBase + OffSuppressXpMult, 0);
        a.Emit(0x48, 0x8B, 0x4C, 0x24, 0x20);
        a.Emit(0x48, 0x85, 0xC9);
        a.Jz("restore");
        a.Emit(0x8B, 0x54, 0x24, 0x28);
        a.CallRipPtr(ctrlBase + OffFnTArrayDestroy);
        a.Emit(0x48, 0x8B, 0x4C, 0x24, 0x20);
        a.CallRipPtr(ctrlBase + OffFnFMemoryFree);
        a.Jmp("restore");

        // Cmd 3: SetLP(PP*, NewLP)
        a.Mark("cmd_lp");
        a.MovEdxRip(ctrlBase + OffCmdArg1);
        a.CallRipPtr(ctrlBase + OffFnSetLP);
        a.Jmp("restore");

        // Cmd 4: Drinker::SetCurrentAlcohol(Drinker*, NewAlcohol, false)
        a.Mark("cmd_alcohol");
        a.MovEdxRip(ctrlBase + OffCmdArg1);
        a.Emit(0x45, 0x31, 0xC0);
        a.CallRipPtr(ctrlBase + OffFnSetAlcohol);
        a.Jmp("restore");

        // Cmd 5: Drinker::SetAlcoholMax(Drinker*, NewMax)
        a.Mark("cmd_drinker_alcmax");
        a.MovEdxRip(ctrlBase + OffCmdArg1);
        a.CallRipPtr(ctrlBase + OffFnDrinkerSetAlcMax);
        a.Jmp("restore");

        // Cmd 6: PP::SetAlcoholMax(PP*, NewMax)
        a.Mark("cmd_pp_alcmax");
        a.MovEdxRip(ctrlBase + OffCmdArg1);
        a.CallRipPtr(ctrlBase + OffFnPPSetAlcMax);
        a.Jmp("restore");

        // Cmd 7: PP::SetSkillRank(PP*, SkillID, Rank)
        a.Mark("cmd_skill_rank");
        a.MovEdxRip(ctrlBase + OffCmdArg1);
        a.MovR8dRip(ctrlBase + OffCmdArg2);
        a.CallRipPtr(ctrlBase + OffFnSetSkillRank);
        a.Jmp("restore");

        // Cmd 8: PP::AddCurrentSkillItemInternal(PP*, SkillAsset*, bAllowOverLimit=1)
        a.Mark("cmd_add_skill");
        a.MovRdxRip(ctrlBase + OffCmdArgPtr);
        a.Emit(0x41, 0xB0, 0x01); // mov r8b, 1
        a.CallRipPtr(ctrlBase + OffFnAddSkillInternal);
        a.Jmp("restore");

        // Cmd 9: MG::MakeDupDrink(MG*, DrinkAsset*) -> MG::AddDrinkToHand(MG*, dupDrink)
        a.Mark("cmd_add_drink");
        a.Emit(0x48, 0x89, 0xCB); // mov rbx, rcx (MainGameSubsystem*)
        a.MovRdxRip(ctrlBase + OffCmdArgPtr);
        a.CallRipPtr(ctrlBase + OffFnMakeDupDrink);
        a.Emit(0x48, 0x85, 0xC0);
        a.Jz("restore");
        a.Emit(0x48, 0x89, 0xC2); // mov rdx, rax (dupDrink)
        a.Emit(0x48, 0x89, 0xD9); // mov rcx, rbx (MainGameSubsystem*)
        a.CallRipPtr(ctrlBase + OffFnAddDrinkToHand);
        a.Jmp("restore");

        // Cmd 10: PP::UnlockDrink(PP*, DrinkAsset*)
        a.Mark("cmd_unlock_drink");
        a.MovRdxRip(ctrlBase + OffCmdArgPtr);
        a.CallRipPtr(ctrlBase + OffFnUnlockDrink);
        a.Jmp("restore");

        // Cmd 11: ReadFText(FText*) -> copy up to 127 UTF-16 chars to OutStrBuf
        a.Mark("cmd_read_ftext");
        a.MovRipDwordImm(ctrlBase + OffOutStrLen, 0);
        a.CallRipPtr(ctrlBase + OffFnFTextToString); // returns const FString* in rax
        a.Emit(0x48, 0x85, 0xC0);
        a.Jz("restore");
        a.Emit(0x48, 0x8B, 0x30); // mov rsi, [rax] (wchar_t* Data)
        a.Emit(0x8B, 0x48, 0x08); // mov ecx, [rax+8] (int32 Num)
        a.Emit(0x48, 0x85, 0xF6);
        a.Jz("restore");
        a.Emit(0x85, 0xC9);
        a.Jle("restore");
        a.Emit(0x83, 0xF9, 0x7F); // cmp ecx, 127
        a.Jle("ft_copy");
        a.Emit(0xB9, 0x7F, 0x00, 0x00, 0x00); // mov ecx, 127
        a.Mark("ft_copy");
        a.Emit(0x89, 0xC8); // mov eax, ecx
        a.MovRipEax(ctrlBase + OffOutStrLen);
        a.LeaRdiRip(ctrlBase + OffOutStrBuf);
        a.Emit(0xFC);       // cld
        a.Emit(0xF3, 0x66, 0xA5); // rep movsw (copies ecx UTF-16 chars from rsi -> rdi!)

        a.Mark("restore");
        a.Emit(0x0F, 0x28, 0x44, 0x24, 0x50);
        a.Emit(0x0F, 0x28, 0x4C, 0x24, 0x60);
        a.Emit(0x0F, 0x28, 0x54, 0x24, 0x70);
        a.Emit(0x0F, 0x28, 0x9C, 0x24, 0x80, 0x00, 0x00, 0x00);
        a.Emit(0x48, 0x81, 0xC4, 0x98, 0x00, 0x00, 0x00);
        a.Emit(0x5F, 0x5E, 0x5B, 0x41, 0x5B, 0x41, 0x5A, 0x41, 0x59, 0x41, 0x58, 0x5A, 0x59, 0x58);

        a.Mark("orig");
        a.Emit(0x40, 0x55, 0x53, 0x57, 0x41, 0x54);
        a.JmpAbs(returnAddr);
        return a.Build();
    }

    private void InstallJumpHook(long targetAddr, int stolenLen, long caveAddr)
    {
        if (!_originalBytes.ContainsKey(targetAddr))
        {
            byte[] orig = new byte[stolenLen];
            ReadBytes(targetAddr, orig);
            _originalBytes[targetAddr] = orig;
        }
        byte[] patch = new byte[stolenLen];
        patch[0] = 0xE9;
        int rel = checked((int)(caveAddr - (targetAddr + 5)));
        BinaryPrimitives.WriteInt32LittleEndian(patch.AsSpan(1, 4), rel);
        for (int i = 5; i < stolenLen; i++) patch[i] = 0x90;
        WriteProtectedBytes(targetAddr, patch);
    }

    private void ApplyPatch(long addr, byte[] patchedBytes, bool enable)
    {
        if (!IsAttached || addr == 0) return;
        if (!_originalBytes.ContainsKey(addr))
        {
            byte[] orig = new byte[patchedBytes.Length];
            ReadBytes(addr, orig);
            _originalBytes[addr] = orig;
        }
        WriteProtectedBytes(addr, enable ? patchedBytes : _originalBytes[addr]);
    }

    // --- Public Cheat Switches ---

    /// <summary>0=Off, 1=Lock Coin, 2=No Decrease, 3=Spend Increases (cap 999)</summary>
    public void SetCoinMode(int mode)
    {
        if (!IsAttached || _caveBase == 0) return;
        WriteInt32(_caveBase + OffCoinMode, Math.Clamp(mode, 0, 3));
    }

    public void SetXpMultiplier(int mult)
    {
        if (!IsAttached || _caveBase == 0) return;
        WriteInt32(_caveBase + OffXpMult, Math.Clamp(mult, 1, 999));
    }

    public void SetPlayerAlcoholZero(bool enable)
    {
        if (!IsAttached || _caveBase == 0) return;
        WriteInt32(_caveBase + OffPlayerAlcZero, enable ? 1 : 0);
        if (enable)
        {
            var st = ReadGameState();
            if (st.PlayerDrinkerPtr != 0)
                SendMailboxCommand(4, st.PlayerDrinkerPtr, 0);
        }
    }

    public void SetOpponentAlcoholMultiplier(int mult)
    {
        if (!IsAttached || _caveBase == 0) return;
        WriteInt32(_caveBase + OffOpponentAlcMult, Math.Clamp(mult, 1, 999));
    }

    public void SetInfiniteSkillItems(bool enable)
    {
        ApplyPatch(_addrSkillConsumePatch, new byte[] { 0x90, 0x90, 0x90, 0x90, 0x90, 0x90 }, enable);
    }

    public void SetNoTrickRestrictions(bool enable)
    {
        byte[] canUsePatch = new byte[11];
        canUsePatch[0] = 0x41; canUsePatch[1] = 0xC6; canUsePatch[2] = 0x06; canUsePatch[3] = 0x00;
        canUsePatch[4] = 0xB0; canUsePatch[5] = 0x01;
        canUsePatch[6] = 0xE9;
        int rel = checked((int)(_addrCanUseTrickEpilogue - (_addrCanUseTrickPatch + 11)));
        BinaryPrimitives.WriteInt32LittleEndian(canUsePatch.AsSpan(7, 4), rel);
        ApplyPatch(_addrCanUseTrickPatch, canUsePatch, enable);
        ApplyPatch(_addrTrickCoinCostFn, new byte[] { 0x31, 0xC0, 0xC3 }, enable);
        ApplyPatch(_addrTrickOveruseFn, new byte[] { 0x31, 0xC0, 0xC3 }, enable);
    }

    public void SetInfiniteLP(bool enable)
    {
        ApplyPatch(_addrDecreaseLPPatch, new byte[] { 0x90, 0x90 }, enable);
    }

    /// <summary>mode: 0=Off, 1=Smart Drink-Phase Auto Speed, 2=Global Speed (clamped 1.0..5.0 for UE5 anim sync safety)</summary>
    public void SetSpeedConfig(int mode, float speed)
    {
        if (!IsAttached || _caveBase == 0) return;
        WriteFloat(_caveBase + OffSpeedValue, Math.Clamp(speed, 1.0f, 5.0f));
        WriteInt32(_caveBase + OffSpeedMode, Math.Clamp(mode, 0, 2));
    }

    public void SetGlassXRay(bool enable)
    {
        if (!IsAttached || _caveBase == 0) return;
        WriteInt32(_caveBase + OffGlassXRay, enable ? 1 : 0);
    }

    // --- Instant Actions via Game-Thread Mailbox ---

    public bool SetCoinNow(int newCoin)
    {
        var st = ReadGameState();
        if (st.PlayerProgressPtr == 0) return false;
        int savedMode = ReadInt32(_caveBase + OffCoinMode);
        if (savedMode != 0) WriteInt32(_caveBase + OffCoinMode, 0);
        bool ok = SendMailboxCommand(1, st.PlayerProgressPtr, Math.Clamp(newCoin, 0, GameMaxCoin));
        if (savedMode != 0) WriteInt32(_caveBase + OffCoinMode, savedMode);
        return ok;
    }

    public bool LevelUpNow(int levels = 1)
    {
        var st = ReadGameState();
        if (st.PlayerProgressPtr == 0 || st.PlayerLevel >= GameMaxLevel) return false;
        int maxSteps = Math.Min(levels, GameMaxLevel - st.PlayerLevel);
        bool any = false;
        for (int i = 0; i < maxSteps; i++)
        {
            if (SendMailboxCommand(2, st.PlayerProgressPtr, 0)) any = true;
            else break;
        }
        return any;
    }

    public bool LevelUpToMaxNow()
    {
        var st = ReadGameState();
        if (st.PlayerProgressPtr == 0 || st.PlayerLevel >= GameMaxLevel) return false;
        bool any = false;
        for (int i = 0; i < GameMaxLevel; i++)
        {
            var cur = ReadGameState();
            if (cur.PlayerLevel >= GameMaxLevel) break;
            if (SendMailboxCommand(2, st.PlayerProgressPtr, 0)) any = true;
            else break;
        }
        return any;
    }

    public bool SetLPNow(int newLP, int? newMaxLP = null)
    {
        var st = ReadGameState();
        if (st.PlayerProgressPtr == 0) return false;
        if (newMaxLP.HasValue && newMaxLP.Value >= 1)
        {
            WriteInt32(st.PlayerProgressPtr + 0x248, Math.Clamp(newMaxLP.Value, 1, 99));
        }
        int cap = newMaxLP.HasValue ? Math.Clamp(newMaxLP.Value, 1, 99) : Math.Max(1, st.MaxLP);
        return SendMailboxCommand(3, st.PlayerProgressPtr, Math.Clamp(newLP, 0, cap));
    }

    public bool SetPlayerAlcoholNow(int value)
    {
        var st = ReadGameState();
        if (st.PlayerDrinkerPtr == 0) return false;
        return SendMailboxCommand(4, st.PlayerDrinkerPtr, Math.Max(0, value));
    }

    public bool SetPlayerAlcoholMaxNow(int newMax)
    {
        var st = ReadGameState();
        if (st.PlayerProgressPtr == 0) return false;
        int clamped = Math.Clamp(newMax, 1, 9999);
        bool ok1 = SendMailboxCommand(6, st.PlayerProgressPtr, clamped);
        bool ok2 = st.PlayerDrinkerPtr == 0 || SendMailboxCommand(5, st.PlayerDrinkerPtr, clamped);
        return ok1 || ok2;
    }

    public bool SetOpponentAlcoholNow(int value)
    {
        var st = ReadGameState();
        if (st.OpponentDrinkerPtr == 0) return false;
        return SendMailboxCommand(4, st.OpponentDrinkerPtr, Math.Max(0, value));
    }

    public bool BustOpponentNow(out int appliedValue)
    {
        appliedValue = 0;
        var st = ReadGameState();
        if (st.OpponentDrinkerPtr == 0) return false;
        // Dynamically exceed OpponentAlcoholMax by +50 so any max (even >100) is guaranteed busted
        appliedValue = Math.Max(st.OpponentAlcoholMax, 1) + 50;
        return SendMailboxCommand(4, st.OpponentDrinkerPtr, appliedValue);
    }

    public bool SetOpponentAlcoholMaxNow(int newMax)
    {
        var st = ReadGameState();
        if (st.OpponentDrinkerPtr == 0) return false;
        return SendMailboxCommand(5, st.OpponentDrinkerPtr, Math.Clamp(newMax, 1, 9999));
    }

    // --- Skill & Hand Card Operations ---

    public List<DrinkEntry> GetAllDrinks()
    {
        var list = new List<DrinkEntry>();
        var st = ReadGameState();
        if (st.PlayerProgressPtr == 0) return list;

        // Read unlocked drink pointers from PP + 0x2E0
        var unlockedSet = new HashSet<long>();
        long uData = ReadInt64(st.PlayerProgressPtr + 0x2E0);
        int uNum = ReadInt32(st.PlayerProgressPtr + 0x2E8);
        if (IsValidPtr(uData) && uNum > 0 && uNum <= 512)
        {
            byte[] uBuf = new byte[uNum * 8];
            if (ReadBytes(uData, uBuf))
            {
                for (int i = 0; i < uNum; i++)
                {
                    long p = BinaryPrimitives.ReadInt64LittleEndian(uBuf.AsSpan(i * 8, 8));
                    if (IsValidPtr(p)) unlockedSet.Add(p);
                }
            }
        }

        // Read all drink map from PP + 0x420 (TSparseArray, stride 0x18: int32 ID at +0x0, Asset* at +0x8)
        long mapData = ReadInt64(st.PlayerProgressPtr + 0x420);
        int mapNum = ReadInt32(st.PlayerProgressPtr + 0x428);
        if (!IsValidPtr(mapData) || mapNum <= 0 || mapNum > 512) return list;

        byte[] buf = new byte[mapNum * 0x18];
        if (!ReadBytes(mapData, buf)) return list;

        var seenIds = new HashSet<int>();
        for (int i = 0; i < mapNum; i++)
        {
            int off = i * 0x18;
            int id = BinaryPrimitives.ReadInt32LittleEndian(buf.AsSpan(off, 4));
            long assetPtr = BinaryPrimitives.ReadInt64LittleEndian(buf.AsSpan(off + 8, 8));
            if (id <= 0 || !IsValidPtr(assetPtr) || !seenIds.Add(id)) continue;

            int alc = ReadInt32(assetPtr + 0x4C);
            string name = ReadFTextCached(assetPtr + 0x38, $"Drink #{id}");
            list.Add(new DrinkEntry
            {
                DrinkId = id,
                AssetPtr = assetPtr,
                Name = name,
                Alcohol = alc,
                Unlocked = unlockedSet.Contains(assetPtr)
            });
        }
        list.Sort((a, b) => a.DrinkId.CompareTo(b.DrinkId));
        return list;
    }

    public List<SkillEntry> GetAllSkills()
    {
        var list = new List<SkillEntry>();
        var st = ReadGameState();
        if (st.PlayerProgressPtr == 0) return list;

        // Unlocked SkillIDs from PP + 0x2F0
        var unlockedIds = new HashSet<int>();
        long uData = ReadInt64(st.PlayerProgressPtr + 0x2F0);
        int uNum = ReadInt32(st.PlayerProgressPtr + 0x2F8);
        if (IsValidPtr(uData) && uNum > 0 && uNum <= 512)
        {
            byte[] uBuf = new byte[uNum * 8];
            if (ReadBytes(uData, uBuf))
            {
                for (int i = 0; i < uNum; i++)
                {
                    long p = BinaryPrimitives.ReadInt64LittleEndian(uBuf.AsSpan(i * 8, 8));
                    if (IsValidPtr(p))
                    {
                        int sid = ReadInt32(p + 0x34);
                        if (sid > 0) unlockedIds.Add(sid);
                    }
                }
            }
        }

        // Skill Ranks TMap<int32, int32> at PP + 0x338 (stride 0x10: int32 ID at +0x0, int32 Rank at +0x4)
        var ranks = new Dictionary<int, int>();
        long rData = ReadInt64(st.PlayerProgressPtr + 0x338);
        int rNum = ReadInt32(st.PlayerProgressPtr + 0x340);
        if (IsValidPtr(rData) && rNum > 0 && rNum <= 512)
        {
            byte[] rBuf = new byte[rNum * 0x10];
            if (ReadBytes(rData, rBuf))
            {
                for (int i = 0; i < rNum; i++)
                {
                    int sid = BinaryPrimitives.ReadInt32LittleEndian(rBuf.AsSpan(i * 0x10, 4));
                    int rk = BinaryPrimitives.ReadInt32LittleEndian(rBuf.AsSpan(i * 0x10 + 4, 4));
                    if (sid > 0 && rk >= 1 && rk <= 3) ranks[sid] = rk;
                }
            }
        }

        // All SkillItems map at PP + 0x470 (stride 0x18: int32 ID at +0x0, Asset* at +0x8)
        long mapData = ReadInt64(st.PlayerProgressPtr + 0x470);
        int mapNum = ReadInt32(st.PlayerProgressPtr + 0x478);
        if (!IsValidPtr(mapData) || mapNum <= 0 || mapNum > 512) return list;

        byte[] buf = new byte[mapNum * 0x18];
        if (!ReadBytes(mapData, buf)) return list;

        var seenIds = new HashSet<int>();
        for (int i = 0; i < mapNum; i++)
        {
            int off = i * 0x18;
            int id = BinaryPrimitives.ReadInt32LittleEndian(buf.AsSpan(off, 4));
            long assetPtr = BinaryPrimitives.ReadInt64LittleEndian(buf.AsSpan(off + 8, 8));
            if (id <= 0 || !IsValidPtr(assetPtr) || !seenIds.Add(id)) continue;

            string name = ReadFTextCached(assetPtr + 0x38, $"Skill #{id}");
            list.Add(new SkillEntry
            {
                SkillId = id,
                AssetPtr = assetPtr,
                Name = name,
                Unlocked = unlockedIds.Contains(id),
                Rank = ranks.TryGetValue(id, out int r) ? r : (unlockedIds.Contains(id) ? 1 : 0)
            });
        }
        list.Sort((a, b) => a.SkillId.CompareTo(b.SkillId));
        return list;
    }

    public bool SetSkillRankNow(int skillId, int rank)
    {
        var st = ReadGameState();
        if (st.PlayerProgressPtr == 0 || skillId <= 0) return false;
        return SendMailboxCommand(7, st.PlayerProgressPtr, skillId, Math.Clamp(rank, 1, 3));
    }

    public int MaxAllUnlockedSkillsNow()
    {
        var skills = GetAllSkills();
        int count = 0;
        foreach (var sk in skills)
        {
            if (sk.Unlocked && sk.Rank < 3)
            {
                if (SetSkillRankNow(sk.SkillId, 3)) count++;
            }
        }
        return count;
    }

    public bool UnlockDrinkNow(long drinkAssetPtr)
    {
        var st = ReadGameState();
        if (st.PlayerProgressPtr == 0 || !IsValidPtr(drinkAssetPtr)) return false;
        return SendMailboxCommand(10, st.PlayerProgressPtr, 0, 0, drinkAssetPtr);
    }

    /// <summary>Unlocks all drinks natively, which also triggers the game's own RefreshUnlockedSkillItems (0x4E0B9D0).</summary>
    public int UnlockAllDrinksAndSkillsNow()
    {
        var st = ReadGameState();
        if (st.PlayerProgressPtr == 0) return 0;
        var drinks = GetAllDrinks();
        int count = 0;
        foreach (var d in drinks)
        {
            if (!d.Unlocked)
            {
                if (SendMailboxCommand(10, st.PlayerProgressPtr, 0, 0, d.AssetPtr))
                    count++;
            }
        }
        return count;
    }

    public bool AddSkillCardToHandNow(long skillAssetPtr)
    {
        var st = ReadGameState();
        if (st.PlayerProgressPtr == 0 || !IsValidPtr(skillAssetPtr)) return false;
        return SendMailboxCommand(8, st.PlayerProgressPtr, 0, 0, skillAssetPtr);
    }

    public bool AddDrinkCardToHandNow(long drinkAssetPtr)
    {
        var st = ReadGameState();
        if (st.MainGameSubsystemPtr == 0 || !IsValidPtr(drinkAssetPtr)) return false;
        return SendMailboxCommand(9, st.MainGameSubsystemPtr, 0, 0, drinkAssetPtr);
    }

    public bool EnqueueNextDrinkCard(long drinkAssetPtr, out int queueCount)
    {
        queueCount = 0;
        if (!IsAttached || _caveBase == 0 || !IsValidPtr(drinkAssetPtr)) return false;
        int head = ReadInt32(_caveBase + OffDrinkQueueHead);
        int tail = ReadInt32(_caveBase + OffDrinkQueueTail);
        int pending = tail - head;
        if (pending < 0 || pending >= 15) return false;
        int slot = tail & 15;
        WriteInt64(_caveBase + OffDrinkQueueData + slot * 8L, drinkAssetPtr);
        WriteInt32(_caveBase + OffDrinkQueueTail, tail + 1);
        queueCount = pending + 1;
        return true;
    }

    public void ClearDrinkQueue()
    {
        if (!IsAttached || _caveBase == 0) return;
        int tail = ReadInt32(_caveBase + OffDrinkQueueTail);
        WriteInt32(_caveBase + OffDrinkQueueHead, tail);
    }

    public int GetPendingDrinkQueueCount()
    {
        if (!IsAttached || _caveBase == 0) return 0;
        int head = ReadInt32(_caveBase + OffDrinkQueueHead);
        int tail = ReadInt32(_caveBase + OffDrinkQueueTail);
        return Math.Clamp(tail - head, 0, 16);
    }

    private string ReadFTextCached(long ftextAddr, string fallback)
    {
        if (_nameCache.TryGetValue(ftextAddr, out string? cached)) return cached;
        if (!SendMailboxCommand(11, ftextAddr, 0)) return fallback;
        int len = ReadInt32(_caveBase + OffOutStrLen);
        if (len <= 0 || len > 127) return fallback;
        byte[] raw = new byte[len * 2];
        if (!ReadBytes(_caveBase + OffOutStrBuf, raw)) return fallback;
        string s = Encoding.Unicode.GetString(raw).TrimEnd('\0').Trim();
        if (string.IsNullOrWhiteSpace(s)) return fallback;
        _nameCache[ftextAddr] = s;
        return s;
    }

    private bool SendMailboxCommand(int cmdCode, long targetPtr, int arg1, int arg2 = 0, long argPtr = 0)
    {
        if (!IsAttached || _caveBase == 0 || targetPtr == 0) return false;
        WriteInt64(_caveBase + OffCmdTargetPtr, targetPtr);
        WriteInt32(_caveBase + OffCmdArg1, arg1);
        WriteInt32(_caveBase + OffCmdArg2, arg2);
        WriteInt64(_caveBase + OffCmdArgPtr, argPtr);
        WriteInt32(_caveBase + OffCmdCode, cmdCode);

        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < 650)
        {
            if (ReadInt32(_caveBase + OffCmdCode) == 0) return true;
            Thread.Sleep(4);
        }
        WriteInt32(_caveBase + OffCmdCode, 0);
        return false;
    }

    // --- Live UE5 Object Pointer Chain Reader ---

    public GameState ReadGameState()
    {
        if (!IsAttached) return new GameState { Attached = false };

        int heartbeat = _caveBase != 0 ? ReadInt32(_caveBase + OffCmdStatus) : 0;
        long gEngine = ReadInt64(_addrGEnginePtr);
        if (!IsValidPtr(gEngine))
            return new GameState { Attached = true, Pid = _pid, Heartbeat = heartbeat };

        long worldListData = ReadInt64(gEngine + 0x12B0);
        int worldListNum = ReadInt32(gEngine + 0x12B8);
        if (!IsValidPtr(worldListData) || worldListNum <= 0 || worldListNum > 16)
            return new GameState { Attached = true, Pid = _pid, Heartbeat = heartbeat };

        long world = 0, gameInstance = 0;
        for (int i = 0; i < worldListNum; i++)
        {
            long ctx = ReadInt64(worldListData + i * 8L);
            if (!IsValidPtr(ctx)) continue;
            long w = ReadInt64(ctx + 0x2C0);
            if (!IsValidPtr(w)) continue;
            long gi = ReadInt64(w + 0x228);
            if (IsValidPtr(gi)) { world = w; gameInstance = gi; break; }
        }

        if (world == 0 || gameInstance == 0)
            return new GameState { Attached = true, Pid = _pid, Heartbeat = heartbeat };

        long persistentLevel = ReadInt64(world + 0x30);
        long worldSettings = IsValidPtr(persistentLevel) ? ReadInt64(persistentLevel + 0x2B8) : 0;
        if (!IsValidPtr(worldSettings)) worldSettings = 0;

        long scPlayerProg = ReadInt64(_addrStaticClassPlayerProgressPtr);
        long scMainGame = ReadInt64(_addrStaticClassMainGamePtr);

        long ppSub = LookupSubsystemMap(gameInstance + 0x100, scPlayerProg);
        long mgSub = LookupSubsystemMap(world + 0x9E8, scMainGame);

        long mgAsc = 0;
        if (IsValidPtr(mgSub))
        {
            long director = ReadInt64(mgSub + 0xA8);
            if (IsValidPtr(director))
            {
                long asc = ReadInt64(director + 0x330);
                if (IsValidPtr(asc)) mgAsc = asc;
            }
        }

        // Push live WorldSettings & MainGameASC pointers to Cave5 for Smart Drink-Phase Speedup
        if (_caveBase != 0)
        {
            if (worldSettings != 0 && worldSettings != _lastWorldSettingsPtr)
            {
                _lastWorldSettingsPtr = worldSettings;
                WriteFloat(_caveBase + OffLastAppliedSpeed, 0.0f); // force resync on level transition
            }
            WriteInt64(_caveBase + OffWorldSettingsPtr, worldSettings);
            WriteInt64(_caveBase + OffMainGameAscPtr, mgAsc);
        }

        int coin = 0, maxCoin = GameMaxCoin, level = 0, rawXp = 0, lp = 0, maxLp = 0, baseAlcMax = 0, effAlcMax = 0;
        if (IsValidPtr(ppSub))
        {
            coin = ReadInt32(ppSub + 0x238);
            baseAlcMax = ReadInt32(ppSub + 0x23C);
            effAlcMax = ReadInt32(ppSub + 0x1E8);
            lp = ReadInt32(ppSub + 0x244);
            maxLp = ReadInt32(ppSub + 0x248);
            level = ReadInt32(ppSub + 0x24C);
            rawXp = ReadInt32(ppSub + 0x250);
            long cfg = ReadInt64(ppSub + 0x2D0);
            if (IsValidPtr(cfg))
            {
                int cfgMaxCoin = ReadInt32(cfg + 0xC4);
                if (cfgMaxCoin > 0 && cfgMaxCoin <= 999999) maxCoin = cfgMaxCoin;
            }
        }

        long playerDrinker = 0, oppDrinker = 0;
        int pAlc = 0, pAlcMax = 0, oAlc = 0, oAlcMax = 0;
        if (IsValidPtr(mgSub))
        {
            long playerActor = ReadInt64(mgSub + 0xB0);
            if (IsValidPtr(playerActor))
            {
                long d = ReadInt64(playerActor + 0x340);
                if (IsValidPtr(d)) { playerDrinker = d; pAlc = ReadInt32(d + 0x124); pAlcMax = ReadInt32(d + 0x12C); }
            }
            long famActor = ReadInt64(mgSub + 0xB8);
            if (IsValidPtr(famActor))
            {
                long d = ReadInt64(famActor + 0x340);
                if (IsValidPtr(d)) { oppDrinker = d; oAlc = ReadInt32(d + 0x124); oAlcMax = ReadInt32(d + 0x12C); }
            }
        }

        return new GameState
        {
            Attached = true,
            Pid = _pid,
            WorldReady = IsValidPtr(ppSub),
            InBattle = playerDrinker != 0 || oppDrinker != 0,
            Heartbeat = heartbeat,
            WorldSettingsPtr = worldSettings,
            MainGameSubsystemPtr = mgSub,
            MainGameAscPtr = mgAsc,
            IsSelectionPhaseActive = _caveBase != 0 && ReadInt32(_caveBase + OffLastPhaseActive) != 0,
            AppliedTimeDilation = _caveBase != 0 ? ReadFloat(_caveBase + OffLastAppliedSpeed) : 1.0f,
            PlayerProgressPtr = ppSub,
            Coin = coin,
            MaxCoin = maxCoin,
            PlayerLevel = level,
            RawTotalXP = rawXp,
            LP = lp,
            MaxLP = maxLp,
            BaseAlcoholMax = baseAlcMax,
            EffectiveAlcoholMax = effAlcMax,
            PlayerDrinkerPtr = playerDrinker,
            PlayerAlcohol = pAlc,
            PlayerAlcoholMax = pAlcMax,
            OpponentDrinkerPtr = oppDrinker,
            OpponentAlcohol = oAlc,
            OpponentAlcoholMax = oAlcMax,
            PendingDrinkQueueCount = GetPendingDrinkQueueCount(),
        };
    }

    private long LookupSubsystemMap(long collectionAddr, long targetClassPtr)
    {
        if (!IsValidPtr(collectionAddr) || !IsValidPtr(targetClassPtr)) return 0;
        long mapAddr = collectionAddr + 0x8;
        long dataPtr = ReadInt64(mapAddr);
        int arrayNum = ReadInt32(mapAddr + 0x8);
        if (!IsValidPtr(dataPtr) || arrayNum <= 0 || arrayNum > 256) return 0;

        byte[] buf = new byte[arrayNum * 0x18];
        if (!ReadBytes(dataPtr, buf)) return 0;

        for (int i = 0; i < arrayNum; i++)
        {
            int off = i * 0x18;
            long key = BinaryPrimitives.ReadInt64LittleEndian(buf.AsSpan(off, 8));
            if (key == targetClassPtr)
            {
                long val = BinaryPrimitives.ReadInt64LittleEndian(buf.AsSpan(off + 8, 8));
                if (IsValidPtr(val)) return val;
            }
        }
        return 0;
    }

    private static bool IsValidPtr(long p) => p > 0x10000 && p < 0x00007FFFFFFFFFFF;

    private long AllocateNearModule(int size)
    {
        const long step = 0x10000;
        const long maxDist = 0x60000000;
        long startHigh = ((_moduleBase + _moduleSize) + (step - 1)) & ~(step - 1);
        for (long addr = startHigh; addr < _moduleBase + maxDist; addr += step)
        {
            IntPtr res = NativeMethods.VirtualAllocEx(_hProcess, new IntPtr(addr), new UIntPtr((uint)size),
                NativeMethods.MEM_COMMIT | NativeMethods.MEM_RESERVE, NativeMethods.PAGE_EXECUTE_READWRITE);
            if (res != IntPtr.Zero) return res.ToInt64();
        }
        long startLow = (_moduleBase - step) & ~(step - 1);
        long minLow = Math.Max(0x10000000, _moduleBase - maxDist);
        for (long addr = startLow; addr >= minLow; addr -= step)
        {
            IntPtr res = NativeMethods.VirtualAllocEx(_hProcess, new IntPtr(addr), new UIntPtr((uint)size),
                NativeMethods.MEM_COMMIT | NativeMethods.MEM_RESERVE, NativeMethods.PAGE_EXECUTE_READWRITE);
            if (res != IntPtr.Zero) return res.ToInt64();
        }
        return 0;
    }

    private bool ReadBytes(long addr, byte[] buf) =>
        NativeMethods.ReadProcessMemory(_hProcess, new IntPtr(addr), buf, buf.Length, out IntPtr read)
        && read.ToInt64() == buf.Length;

    private bool WriteBytes(long addr, byte[] buf) =>
        NativeMethods.WriteProcessMemory(_hProcess, new IntPtr(addr), buf, buf.Length, out IntPtr written)
        && written.ToInt64() == buf.Length;

    private void WriteProtectedBytes(long addr, byte[] buf)
    {
        NativeMethods.VirtualProtectEx(_hProcess, new IntPtr(addr), new UIntPtr((uint)buf.Length),
            NativeMethods.PAGE_EXECUTE_READWRITE, out uint oldProtect);
        WriteBytes(addr, buf);
        NativeMethods.VirtualProtectEx(_hProcess, new IntPtr(addr), new UIntPtr((uint)buf.Length),
            oldProtect, out _);
        NativeMethods.FlushInstructionCache(_hProcess, new IntPtr(addr), new UIntPtr((uint)buf.Length));
    }

    private int ReadInt32(long addr)
    {
        byte[] b = new byte[4];
        return ReadBytes(addr, b) ? BinaryPrimitives.ReadInt32LittleEndian(b) : 0;
    }

    private float ReadFloat(long addr)
    {
        byte[] b = new byte[4];
        return ReadBytes(addr, b) ? BinaryPrimitives.ReadSingleLittleEndian(b) : 0f;
    }

    private long ReadInt64(long addr)
    {
        byte[] b = new byte[8];
        return ReadBytes(addr, b) ? BinaryPrimitives.ReadInt64LittleEndian(b) : 0;
    }

    private void WriteInt32(long addr, int val)
    {
        byte[] b = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(b, val);
        WriteBytes(addr, b);
    }

    private void WriteFloat(long addr, float val)
    {
        byte[] b = new byte[4];
        BinaryPrimitives.WriteSingleLittleEndian(b, val);
        WriteBytes(addr, b);
    }

    private void WriteInt64(long addr, long val)
    {
        byte[] b = new byte[8];
        BinaryPrimitives.WriteInt64LittleEndian(b, val);
        WriteBytes(addr, b);
    }

    private static int FindPatternUnique(byte[] haystack, string pattern, out int matchCount)
    {
        var parts = pattern.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        byte[] pat = new byte[parts.Length];
        bool[] mask = new bool[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i] is "??" or "?") mask[i] = false;
            else { pat[i] = Convert.ToByte(parts[i], 16); mask[i] = true; }
        }
        int bestS = 0, bestL = 0, curS = 0, curL = 0;
        for (int i = 0; i < mask.Length; i++)
        {
            if (mask[i]) { if (curL == 0) curS = i; curL++; if (curL > bestL) { bestS = curS; bestL = curL; } }
            else curL = 0;
        }
        ReadOnlySpan<byte> anchor = pat.AsSpan(bestS, bestL);
        ReadOnlySpan<byte> hay = haystack;
        int pos = 0, firstMatch = -1;
        matchCount = 0;
        while (pos <= hay.Length - bestL)
        {
            int rel = hay.Slice(pos).IndexOf(anchor);
            if (rel < 0) break;
            int idx = pos + rel;
            int start = idx - bestS;
            if (start >= 0 && start + pat.Length <= hay.Length)
            {
                bool ok = true;
                for (int j = 0; j < pat.Length; j++)
                    if (mask[j] && hay[start + j] != pat[j]) { ok = false; break; }
                if (ok)
                {
                    if (firstMatch < 0) firstMatch = start;
                    matchCount++;
                    if (matchCount > 1) return -1;
                }
            }
            pos = idx + 1;
        }
        return matchCount == 1 ? firstMatch : -1;
    }

    public static int RunOfflineSelfTest(string exePath)
    {
        if (!File.Exists(exePath)) { Console.WriteLine($"ERROR: Exe not found: {exePath}"); return 2; }
        byte[] file = File.ReadAllBytes(exePath);
        int peOff = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(0x3C, 4));
        int numSec = BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(peOff + 6, 2));
        int optSize = BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(peOff + 20, 2));
        int secOff = peOff + 24 + optSize;
        int textRva = 0, textRaw = 0, textRawSize = 0;
        for (int i = 0; i < numSec; i++)
        {
            int o = secOff + i * 40;
            if (Encoding.ASCII.GetString(file, o, 8).TrimEnd('\0') == ".text")
            {
                textRva = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(o + 12, 4));
                textRawSize = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(o + 16, 4));
                textRaw = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(o + 20, 4));
                break;
            }
        }
        byte[] textBuf = new byte[textRawSize];
        Buffer.BlockCopy(file, textRaw, textBuf, 0, textRawSize);
        int ResolveRel32Rva(int fieldRva) =>
            fieldRva + 4 + BinaryPrimitives.ReadInt32LittleEndian(textBuf.AsSpan(fieldRva - textRva, 4));

        var patterns = new (string Name, string Pat)[]
        {
            ("UGameEngine::Tick", "40 55 53 57 41 54 41 56 48 8D 6C 24 C9 48 81 EC E0 00 00 00 0F 29 B4 24 C0 00 00 00"),
            ("SetCoinInternal", "8B B1 38 02 00 00 3B D0 0F 4C C2 33 FF 85 C0 0F 4F F8 3B F7 0F 84 ?? ?? ?? ?? 89 B9 38 02 00 00"),
            ("SetCoin", "41 B0 01 E9 08 00 00 00 CC CC CC CC CC CC CC CC 48 89 5C 24 20 56 57 41 56 48 83 EC 20 48 8B 81 D0 02 00 00"),
            ("SetLP", "40 53 48 83 EC 20 8B 81 48 02 00 00 48 8B D9 3B D0 0F 4C C2 33 C9 85 C0 0F 4F C8 8B 83 44 02 00 00"),
            ("DecreaseLP", "8B 91 44 02 00 00 FF CA C6 81 99 01 00 00 00 E9"),
            ("AddBattleXP", "4C 8B DC 55 56 57 48 83 EC 60 8B 81 58 02 00 00 33 ED 45 85 C0 89 A9 58 02 00 00"),
            ("AddBattleXP_Hook", "48 63 91 50 02 00 00 49 89 5B 10 49 63 C0 48 03 D0 4D 89 63 E0 B8 FF FF FF 7F"),
            ("GetXPToNextLevel", "48 89 5C 24 20 55 48 83 EC 20 48 83 B9 D8 02 00 00 00 48 8B D9 75 0F 33 ED"),
            ("Drinker::Drink", "8B 86 24 01 00 00 89 86 28 01 00 00 42 8D 0C 28 41 8B C6 85 C9 0F 4F C1 8B 8E 2C 01 00 00 89 86 24 01 00 00"),
            ("Drinker::AddCurrentAlcohol", "48 89 5C 24 08 57 48 83 EC 20 8B FA 48 8B D9 85 D2 7E 15 01 91 9C 01 00 00"),
            ("Drinker::SetCurrentAlcohol", "40 53 48 83 EC 20 8B 81 24 01 00 00 48 8B D9 89 81 28 01 00 00 33 C0 85 D2 0F 4F C2 89 81 24 01 00 00"),
            ("SkillItemConsume", "FF 88 A4 00 00 00 48 8B 41 68 83 B8 A4 00 00 00 00 0F 8F"),
            ("MainGame::CanUseTrick", "80 BA 30 01 00 00 00 74 0B 41 C6 00 07 32 C0 E9 ?? ?? ?? ?? 80 BA A2 00 00 00 00 74 22"),
            ("GetTrickUseCoinCost", "40 53 48 83 EC 20 48 8B D9 E8 ?? ?? ?? ?? 48 85 C0 74 0F 48 8B C8 E8 ?? ?? ?? ?? F3 0F 10 50 1C EB 08"),
            ("IsTrickOveruse", "48 89 5C 24 08 48 89 74 24 10 57 48 83 EC 20 48 8B D1 48 8B 0D ?? ?? ?? ?? 48 85 C9 0F 84 F1 00 00 00"),
            ("Drinker::PlayerCheck", "48 8B B9 A8 00 00 00 8B F2 48 8B D9 48 85 FF 74 5F 33 C9 E8"),
            ("Drinker::SetAlcoholMax", "40 53 48 83 EC 20 33 C0 48 8B D9 85 D2 0F 48 D0 89 91 2C 01 00 00 85 D2 7E 20"),
            ("PP::SetAlcoholMax", "40 53 48 83 EC 20 48 8B 81 D0 02 00 00 48 8B D9 48 85 C0 74 08 8B 80 D8 00 00 00"),
            ("PP::SetSkillRank", "85 D2 0F 84 50 01 00 00 89 54 24 10 53 57 48 83 EC 48 B8 03 00 00 00 48 63 DA"),
            ("PP::AddSkillInternal", "48 85 D2 0F 84 2A 01 00 00 48 89 5C 24 18 48 89 6C 24 20 56 48 83 EC 20 48 89 7C 24 30 41 0F B6 E8"),
            ("PP::UnlockDrink", "48 89 5C 24 08 57 48 83 EC 20 48 8B D9 E8 ?? ?? ?? ?? 48 8B F8 48 85 C0 74 43 B2 01 48 8B CB E8 ?? ?? ?? ?? 80 BB 1A 04 00 00 00"),
            ("MG::MakeDupDrink", "48 89 5C 24 08 48 89 74 24 18 57 48 83 EC 20 48 8B FA 48 8B F1 48 85 D2 0F 84 B1 00 00 00"),
            ("MG::AddDrinkToHand", "48 89 5C 24 10 48 89 74 24 18 57 48 83 EC 20 80 3D ?? ?? ?? ?? 00 48 8B DA 48 8B F1 74 0D 48 85 D2 74 08 48 8B CA E8 ?? ?? ?? ?? 8B 86 F8 01 00 00"),
            ("GlassBoard::CloseLoop", "48 81 C1 48 01 00 00 48 8B 01 FF 50 18 84 C0 75 49 49 8B BD 10 03 00 00 49 63 85 18 03 00 00"),
            ("Glass::OpenToPlayer", "48 89 5C 24 08 48 89 6C 24 10 48 89 74 24 18 57 48 83 EC 30 0F B6 F2 49 8B F8 48 8B 15 ?? ?? ?? ?? 48 8B D9 E8"),
            ("FText::ToString", "40 53 48 83 EC 20 48 8B D9 E8 ?? ?? ?? ?? 48 8B 0B 48 8B 01 48 83 C4 20 5B 48 FF 60 28"),
            ("Tag::CoinFlipRef", "48 8B 15 ?? ?? ?? ?? 48 8D 88 48 01 00 00 48 8B 01 FF 50 18 84 C0 74 62 48 8D 8B 04 01 00 00"),
            ("MG::PickRandomDrink", "48 8B C4 55 53 48 8D 68 A1 48 81 EC F8 00 00 00 48 89 70 08 33 DB 4C 89 70 E0 0F B6 F2 4C 89 78 D8 4C 8B F1 4D 8B F8"),
        };

        var found = new Dictionary<string, int>();
        bool allOk = true;
        foreach (var (name, pat) in patterns)
        {
            int idx = FindPatternUnique(textBuf, pat, out int cnt);
            if (idx < 0) { Console.WriteLine($"FAIL {name}: count={cnt}"); allOk = false; }
            else { found[name] = textRva + idx; Console.WriteLine($"OK   {name,-28} RVA=0x{textRva + idx:X8}"); }
        }
        if (!allOk) return 1;

        int closeFromPlayer = ResolveRel32Rva(found["GlassBoard::CloseLoop"] + 0x4C + 1);
        int tagCoinFlip = ResolveRel32Rva(found["Tag::CoinFlipRef"] + 3);
        int gEngine = ResolveRel32Rva(found["IsTrickOveruse"] + 0x12 + 3);
        Console.WriteLine($"RESOLVED GEngine=0x{gEngine:X} CloseFromPlayer=0x{closeFromPlayer:X} TagCoinFlip=0x{tagCoinFlip:X}");

        long baseAddr = 0x140000000;
        long caveBase = 0x150000000;
        var caves = new (string Name, long Addr, byte[] Code)[]
        {
            ("Cave1_Coin",       caveBase + 0x400, BuildCoinCave(caveBase + 0x400, caveBase, baseAddr + found["SetCoinInternal"] + 11 + 7)),
            ("Cave2_XP",         caveBase + 0x500, BuildXpCave(caveBase + 0x500, caveBase, baseAddr + found["AddBattleXP_Hook"] + 7)),
            ("Cave3_Drink",      caveBase + 0x600, BuildDrinkCave(caveBase + 0x600, caveBase, baseAddr + found["Drinker::Drink"] + 12)),
            ("Cave4_AddAlcohol", caveBase + 0x780, BuildAddAlcoholCave(caveBase + 0x780, caveBase, baseAddr + found["Drinker::AddCurrentAlcohol"] + 5)),
            ("Cave6_GlassXRay",  caveBase + 0x900, BuildGlassXRayCave(caveBase + 0x900, caveBase, baseAddr + closeFromPlayer + 5)),
            ("Cave7_PickDrink",  caveBase + 0x980, BuildPickDrinkCave(caveBase + 0x980, caveBase, baseAddr + found["MG::PickRandomDrink"] + 5)),
            ("Cave5_Tick",       caveBase + 0xB00, BuildTickMailboxCave(caveBase + 0xB00, caveBase, baseAddr + found["UGameEngine::Tick"] + 6)),
        };
        foreach (var (name, addr, code) in caves)
            Console.WriteLine($"CAVE {name} 0x{addr:X} {Convert.ToHexString(code)}");
        return 0;
    }

    public void Dispose() => Detach();
}
