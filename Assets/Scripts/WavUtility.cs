using System;
using UnityEngine;
using System.IO;
using System.Collections.Generic;

public static class WavUtility
{
    public static byte[] FromAudioClip(AudioClip clip)
    {
        MemoryStream stream = new MemoryStream();
        const int headerSize = 44;

        int sampleCount = clip.samples * clip.channels;
        short[] intData = new short[sampleCount];
        float[] samples = new float[sampleCount];
        clip.GetData(samples, 0);

        byte[] bytesData = new byte[sampleCount * 2];
        const float rescaleFactor = 32767;

        for (int i = 0; i < samples.Length; i++)
        {
            intData[i] = (short)(samples[i] * rescaleFactor);
            byte[] byteArr = BitConverter.GetBytes(intData[i]);
            byteArr.CopyTo(bytesData, i * 2);
        }

        int byteLength = bytesData.Length;
        using (BinaryWriter writer = new BinaryWriter(stream))
        {
            writer.Write(new char[4] { 'R', 'I', 'F', 'F' });
            writer.Write(byteLength + headerSize - 8);
            writer.Write(new char[4] { 'W', 'A', 'V', 'E' });
            writer.Write(new char[4] { 'f', 'm', 't', ' ' });
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)clip.channels);
            writer.Write(clip.frequency);
            writer.Write(clip.frequency * clip.channels * 2);
            writer.Write((short)(clip.channels * 2));
            writer.Write((short)16);
            writer.Write(new char[4] { 'd', 'a', 't', 'a' });
            writer.Write(byteLength);
            writer.Write(bytesData);
        }

        return stream.ToArray();
    }
}
