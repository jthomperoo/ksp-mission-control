using System;
using System.Text;

namespace KspMissionControl
{
    enum OpCode : byte
    {
        Text = 0x1,
        Close = 0x8,
        Ping = 0x9,
        Pong = 0xA
    }

    class WebSocketFrame
    {
        public OpCode OpCode;
        public byte[] Payload;

        public WebSocketFrame(OpCode opCode, byte[] payload)
        {
            OpCode = opCode;
            Payload = payload;
        }

        public static WebSocketFrame Text(string message)
        {
            return new WebSocketFrame(OpCode.Text, Encoding.UTF8.GetBytes(message));
        }

        /// <summary>
        /// Encode a frame to send to the client. Server frames are not masked.
        /// </summary>
        public byte[] ToBytes()
        {
            int headerSize = 2;
            if (Payload.Length > 65535)
                headerSize += 8;
            else if (Payload.Length > 125)
                headerSize += 2;

            byte[] bytes = new byte[headerSize + Payload.Length];
            bytes[0] = (byte)(0x80 | (byte)OpCode); // FIN + opcode
            if (Payload.Length <= 125)
            {
                bytes[1] = (byte)Payload.Length;
            }
            else if (Payload.Length <= 65535)
            {
                bytes[1] = 126;
                bytes[2] = (byte)(Payload.Length >> 8);
                bytes[3] = (byte)(Payload.Length);
            }
            else
            {
                bytes[1] = 127;
                long len = Payload.Length;
                for (int i = 0; i < 8; i++)
                    bytes[2 + i] = (byte)(len >> (56 - i * 8));
            }

            Array.Copy(Payload, 0, bytes, headerSize, Payload.Length);
            return bytes;
        }

        /// <summary>
        /// Read a frame from client data. Client frames must be masked.
        /// Returns null if not enough data is available.
        /// </summary>
        public static WebSocketFrame FromBytes(byte[] data, int offset, int count, out int bytesConsumed)
        {
            bytesConsumed = 0;
            if (count < 2)
                return null;

            byte first = data[offset];
            byte second = data[offset + 1];

            OpCode opCode = (OpCode)(first & 0x0F);
            bool masked = (second & 0x80) != 0;
            int payloadLength = second & 0x7F;
            int headerSize = 2;

            if (payloadLength == 126)
            {
                headerSize += 2;
                if (count < headerSize)
                    return null;
                payloadLength = (data[offset + 2] << 8) | data[offset + 3];
            }
            else if (payloadLength == 127)
            {
                headerSize += 8;
                if (count < headerSize)
                    return null;
                payloadLength = 0;
                for (int i = 0; i < 8; i++)
                    payloadLength = (payloadLength << 8) | data[offset + 2 + i];
            }

            byte[] maskingKey = null;
            if (masked)
            {
                headerSize += 4;
                if (count < headerSize)
                    return null;
                maskingKey = new byte[4];
                Array.Copy(data, offset + headerSize - 4, maskingKey, 0, 4);
            }

            if (count < headerSize + payloadLength)
                return null;

            byte[] payload = new byte[payloadLength];
            Array.Copy(data, offset + headerSize, payload, 0, payloadLength);
            if (masked)
            {
                for (int i = 0; i < payloadLength; i++)
                    payload[i] = (byte)(payload[i] ^ maskingKey[i % 4]);
            }

            bytesConsumed = headerSize + payloadLength;
            return new WebSocketFrame(opCode, payload);
        }
    }
}
