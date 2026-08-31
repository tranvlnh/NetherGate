using System.Buffers.Binary;
using System.Text;
using Launcher.Core.Warcraft3;
using Launcher.Core.Warcraft3.Types;
using Xunit;

namespace Launcher.Tests;

public class PacketRoundtripTests
{
    [Fact]
    public void ParseGameInfoPacket_ParsesSyntheticPacketSuccessfully()
    {
        using var ms = new MemoryStream();
        using var bw = new BinaryWriter(ms);

        bw.Write((byte)0xF7); // 0: Magic
        bw.Write((byte)0x30); // 1: GameInfoReply OP Code
        bw.Write((ushort)0);  // 2..3: Length placeholder

        // 4..7: GameType "PX3W"
        bw.Write(Encoding.ASCII.GetBytes("PX3W"));

        // 8..11: Version (uint32)
        bw.Write((uint)0x1A);

        // 12..15: GameId = 777 (uint32)
        bw.Write((uint)777);

        // 16..19: EntryKey / ticks (uint32)
        bw.Write((uint)1000);

        // 20+: GameName null-terminated: "My Custom Game\0"
        bw.Write(Encoding.UTF8.GetBytes("My Custom Game\0"));

        // 1 extra byte delimiter
        bw.Write((byte)0);

        // Decoded map block (non-zero bytes for all placeholder fields so null is only at the end)
        var decodedData = new byte[28];
        for (int i = 0; i < decodedData.Length; i++) decodedData[i] = 0x20; // fill with spaces
        
        // map width at offset 5 (128 = 0x0080, let's use 128 = 0x80, 0x01 = 384 or 128 with non-zero high byte 128)
        BinaryPrimitives.WriteUInt16LittleEndian(decodedData.AsSpan(5), 128);
        // map height at offset 7
        BinaryPrimitives.WriteUInt16LittleEndian(decodedData.AsSpan(7), 128);
        // map name at offset 13
        Encoding.UTF8.GetBytes("TestMap.w3x\0").CopyTo(decodedData.AsSpan(13));

        // In WC3 encoding, bytes that are zero are incremented by 1 and marked with bit 0 in mask
        using (var encMs = new MemoryStream())
        {
            for (int i = 0; i < decodedData.Length; i += 7)
            {
                var chunkLen = Math.Min(7, decodedData.Length - i);
                byte mask = 0;
                var chunk = new byte[chunkLen];
                for (int j = 0; j < chunkLen; j++)
                {
                    byte b = decodedData[i + j];
                    if (b == 0)
                    {
                        chunk[j] = 1; // 1 - 1 = 0 when decoded
                        mask |= 0;    // bit is 0
                    }
                    else
                    {
                        chunk[j] = b;
                        mask |= (byte)(1 << ((j + 1) % 8)); // bit is 1
                    }
                }
                encMs.WriteByte(mask);
                encMs.Write(chunk, 0, chunkLen);
            }
            encMs.WriteByte(0); // null terminator for encoded string
            bw.Write(encMs.ToArray());
        }

        // Footer (22 bytes total from end):
        // ^22: SlotsCount (4 bytes)
        bw.Write((uint)8);
        // ^18: GameFlags (4 bytes)
        bw.Write((uint)1);
        // ^14: CurrentPlayers (4 bytes)
        bw.Write((uint)2);
        // ^10: PlayerSlots (4 bytes)
        bw.Write((uint)8);
        // ^6: Map crc / host counter (4 bytes)
        bw.Write((uint)0);
        // ^2: Port (2 bytes)
        bw.Write((ushort)6112);

        var packet = ms.ToArray();
        BinaryPrimitives.WriteUInt16LittleEndian(packet.AsSpan(2), (ushort)packet.Length);

        var gameInfo = WarcraftPacketProcessor.ParseGameInfoPacket(packet);

        Assert.NotNull(gameInfo);
        Assert.Equal(777u, gameInfo.GameId);
        Assert.Equal("My Custom Game", gameInfo.Name);
        Assert.Equal(WarcraftType.TheFrozenThrone, gameInfo.GameType);
        Assert.Equal(8u, gameInfo.SlotsCount);
        Assert.Equal(2u, gameInfo.CurrentPlayersCount);
        Assert.Equal(8u, gameInfo.PlayerSlotsCount);
        Assert.Equal(6112, gameInfo.Port);
        Assert.Equal(128, gameInfo.MapWidth);
        Assert.Equal(128, gameInfo.MapHeight);
        Assert.Equal("TestMap.w3x", gameInfo.MapName);
        Assert.Equal("Medium", gameInfo.MapSizeCategory);
    }
}
