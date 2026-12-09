using System.Buffers.Binary;

namespace PUKEYTrainer;

/// <summary>
/// Minimal, strongly-typed x86-64 assembler with automatic label &amp; RIP-relative displacement resolution.
/// </summary>
internal sealed class AsmBuilder
{
    private readonly long _baseAddr;
    private readonly List<byte> _buf = new();
    private readonly Dictionary<string, int> _labels = new();
    private readonly List<(int PatchOffset, string Label)> _rel32Fixups = new();

    public AsmBuilder(long baseAddr)
    {
        _baseAddr = baseAddr;
    }

    public int Position => _buf.Count;
    public long CurrentAddress => _baseAddr + _buf.Count;

    public void Mark(string label) => _labels[label] = _buf.Count;

    public void Emit(params byte[] bytes) => _buf.AddRange(bytes);

    public void EmitInt32(int value)
    {
        Span<byte> tmp = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(tmp, value);
        for (int i = 0; i < 4; i++) _buf.Add(tmp[i]);
    }

    public void EmitInt64(long value)
    {
        Span<byte> tmp = stackalloc byte[8];
        BinaryPrimitives.WriteInt64LittleEndian(tmp, value);
        for (int i = 0; i < 8; i++) _buf.Add(tmp[i]);
    }

    /// <summary>Emit a 32-bit RIP-relative displacement to an absolute target address, given optional trailing imm bytes.</summary>
    public void EmitRipRel32(long targetAddr, int trailingBytes = 0)
    {
        long nextIp = CurrentAddress + 4 + trailingBytes;
        long delta = targetAddr - nextIp;
        if (delta < int.MinValue || delta > int.MaxValue)
            throw new InvalidOperationException($"RIP-relative target 0x{targetAddr:X} out of 32-bit range from 0x{nextIp:X} (delta=0x{delta:X}).");
        EmitInt32((int)delta);
    }

    /// <summary>E9 rel32 -> label</summary>
    public void Jmp(string label)
    {
        Emit(0xE9);
        _rel32Fixups.Add((_buf.Count, label));
        EmitInt32(0);
    }

    /// <summary>E9 rel32 -> absolute address</summary>
    public void JmpAbs(long targetAddr)
    {
        Emit(0xE9);
        EmitRipRel32(targetAddr);
    }

    /// <summary>0F 8x rel32 -> label</summary>
    public void Jcc(byte ccOpcode2, string label)
    {
        Emit(0x0F, ccOpcode2);
        _rel32Fixups.Add((_buf.Count, label));
        EmitInt32(0);
    }

    public void Jo(string label) => Jcc(0x80, label);
    public void Je(string label) => Jcc(0x84, label);
    public void Jz(string label) => Jcc(0x84, label);
    public void Jne(string label) => Jcc(0x85, label);
    public void Jnz(string label) => Jcc(0x85, label);
    public void Jl(string label) => Jcc(0x8C, label);
    public void Jge(string label) => Jcc(0x8D, label);
    public void Jle(string label) => Jcc(0x8E, label);
    public void Jg(string label) => Jcc(0x8F, label);

    // --- Common RIP-relative memory instructions ---

    /// <summary>mov eax, dword ptr [rip + target]</summary>
    public void MovEaxRip(long target) { Emit(0x8B, 0x05); EmitRipRel32(target); }

    /// <summary>mov dword ptr [rip + target], imm32</summary>
    public void MovRipDwordImm(long target, int imm) { Emit(0xC7, 0x05); EmitRipRel32(target, 4); EmitInt32(imm); }

    /// <summary>cmp dword ptr [rip + target], imm8</summary>
    public void CmpRipDwordImm8(long target, sbyte imm) { Emit(0x83, 0x3D); EmitRipRel32(target, 1); Emit((byte)imm); }

    /// <summary>inc dword ptr [rip + target]</summary>
    public void IncRipDword(long target) { Emit(0xFF, 0x05); EmitRipRel32(target); }

    /// <summary>mov rax, qword ptr [rip + target]</summary>
    public void MovRaxRip(long target) { Emit(0x48, 0x8B, 0x05); EmitRipRel32(target); }

    /// <summary>mov rcx, qword ptr [rip + target]</summary>
    public void MovRcxRip(long target) { Emit(0x48, 0x8B, 0x0D); EmitRipRel32(target); }

    /// <summary>mov edx, dword ptr [rip + target]</summary>
    public void MovEdxRip(long target) { Emit(0x8B, 0x15); EmitRipRel32(target); }

    /// <summary>call qword ptr [rip + target]</summary>
    public void CallRipPtr(long target) { Emit(0xFF, 0x15); EmitRipRel32(target); }

    /// <summary>jmp qword ptr [rip + target]</summary>
    public void JmpRipPtr(long target) { Emit(0xFF, 0x25); EmitRipRel32(target); }

    /// <summary>mov rdx, qword ptr [rip + target]</summary>
    public void MovRdxRip(long target) { Emit(0x48, 0x8B, 0x15); EmitRipRel32(target); }

    /// <summary>mov r8d, dword ptr [rip + target]</summary>
    public void MovR8dRip(long target) { Emit(0x44, 0x8B, 0x05); EmitRipRel32(target); }

    /// <summary>mov dword ptr [rip + target], eax</summary>
    public void MovRipEax(long target) { Emit(0x89, 0x05); EmitRipRel32(target); }

    /// <summary>movss xmm1, dword ptr [rip + target]</summary>
    public void MovssXmm1Rip(long target) { Emit(0xF3, 0x0F, 0x10, 0x0D); EmitRipRel32(target); }

    /// <summary>movss dword ptr [rip + target], xmm1</summary>
    public void MovssRipXmm1(long target) { Emit(0xF3, 0x0F, 0x11, 0x0D); EmitRipRel32(target); }

    /// <summary>ucomiss xmm1, dword ptr [rip + target]</summary>
    public void UcomissXmm1Rip(long target) { Emit(0x0F, 0x2E, 0x0D); EmitRipRel32(target); }

    /// <summary>lea rdi, [rip + target]</summary>
    public void LeaRdiRip(long target) { Emit(0x48, 0x8D, 0x3D); EmitRipRel32(target); }

    /// <summary>cmp eax, dword ptr [rip + target]</summary>
    public void CmpEaxRip(long target) { Emit(0x3B, 0x05); EmitRipRel32(target); }

    /// <summary>lea r8, [rip + target]</summary>
    public void LeaR8Rip(long target) { Emit(0x4C, 0x8D, 0x05); EmitRipRel32(target); }

    public byte[] Build()
    {
        byte[] result = _buf.ToArray();
        foreach (var (patchOff, label) in _rel32Fixups)
        {
            if (!_labels.TryGetValue(label, out int targetOff))
                throw new InvalidOperationException($"Undefined asm label: {label}");
            int rel = targetOff - (patchOff + 4);
            BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(patchOff, 4), rel);
        }
        return result;
    }
}
