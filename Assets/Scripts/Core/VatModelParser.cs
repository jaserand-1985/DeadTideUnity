using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace DeadTide.Core
{
    public sealed class VatClipInfo
    {
        public string Name = "";
        public int StartFrame;
        public int FrameCount;
        public float Duration;
        public bool Loop;
    }

    public sealed class VatModelMetadata
    {
        public int VertexCount;
        public int TextureWidth;
        public int RowsPerFrame;
        public float Fps;
        public int TotalFrames;
        public int IndexCount;
        public int Chunks = 1;
        public int GunBase;
        public float Height = 1.8f;
        public float Scale = 1f;
        public string TextureFile = "";
        public string NormalTextureFile = "";
        public bool IsPacked;
        public Vec3 PackMin;
        public Vec3 PackSize;
        public Dictionary<string, int> Offsets = new Dictionary<string, int>(StringComparer.Ordinal);
        public Dictionary<string, VatClipInfo> Clips = new Dictionary<string, VatClipInfo>(StringComparer.Ordinal);
    }

    public sealed class DecodedVatModel
    {
        public string Name = "";
        public VatModelMetadata Meta = new VatModelMetadata();
        public Vec3[] RestPositions = Array.Empty<Vec3>();
        public Vec3[] RestNormals = Array.Empty<Vec3>();
        public ColorRgb[] VertexColors = Array.Empty<ColorRgb>();
        public float[] TintWeights = Array.Empty<float>();
        public byte[] PartIds = Array.Empty<byte>();
        public byte[] GroupIds = Array.Empty<byte>();
        public float[] Uvs = Array.Empty<float>();
        public int[] Indices = Array.Empty<int>();
        public Vec3[] FramePositions = Array.Empty<Vec3>();
        public Vec3[] FrameNormals = Array.Empty<Vec3>();
    }

    public sealed class DecodedGibChunk
    {
        public int GroupId;
        public Vec3 Center;
        public Vec3[] Positions = Array.Empty<Vec3>();
        public ColorRgb[] Colors = Array.Empty<ColorRgb>();
        public float[] TintWeights = Array.Empty<float>();
    }

    public static class VatModelParser
    {
        public static VatModelMetadata ParseMetadata(string jsonText)
        {
            var root = MiniJson.ParseObject(jsonText);
            var meta = new VatModelMetadata
            {
                VertexCount = GetInt(root, "V", 0),
                TextureWidth = GetInt(root, "W", 0),
                RowsPerFrame = GetInt(root, "rows", 0),
                Fps = GetFloat(root, "fps", 15f),
                TotalFrames = GetInt(root, "frames", 0),
                IndexCount = GetInt(root, "indexCount", 0),
                Chunks = Math.Max(1, GetInt(root, "chunks", 1)),
                GunBase = GetInt(root, "gunBase", 0),
                Height = GetFloat(root, "height", 1.8f),
                Scale = GetFloat(root, "scale", 1f),
                TextureFile = GetString(root, "tex", ""),
                NormalTextureFile = GetString(root, "ntex", "")
            };

            if (root.TryGetValue("offs", out object offsObj) && offsObj is Dictionary<string, object> offsDict)
            {
                foreach (var kv in offsDict)
                {
                    meta.Offsets[kv.Key] = Convert.ToInt32(kv.Value, CultureInfo.InvariantCulture);
                }
            }

            if (root.TryGetValue("pack", out object packObj) && packObj is Dictionary<string, object> packDict)
            {
                meta.IsPacked = true;
                meta.PackMin = ReadVec3(packDict, "min");
                meta.PackSize = ReadVec3(packDict, "size");
            }

            if (root.TryGetValue("clips", out object clipsObj) && clipsObj is Dictionary<string, object> clipsDict)
            {
                foreach (var kv in clipsDict)
                {
                    if (kv.Value is Dictionary<string, object> cd)
                    {
                        meta.Clips[kv.Key] = new VatClipInfo
                        {
                            Name = kv.Key,
                            StartFrame = GetInt(cd, "start", 0),
                            FrameCount = GetInt(cd, "frames", 1),
                            Duration = GetFloat(cd, "dur", 1f),
                            Loop = GetBool(cd, "loop", true)
                        };
                    }
                }
            }

            return meta;
        }

        public static DecodedVatModel LoadFromDirectory(string modelsDirectory, string modelName, bool decodeAllFrames = true)
        {
            string jsonPath = Path.Combine(modelsDirectory, modelName + ".json");
            if (!File.Exists(jsonPath))
            {
                throw new FileNotFoundException($"Missing VAT metadata file: {jsonPath}");
            }

            string jsonText = File.ReadAllText(jsonPath, Encoding.UTF8);
            VatModelMetadata meta = ParseMetadata(jsonText);

            var chunks = new List<byte[]>(meta.Chunks);
            int totalBytes = 0;
            for (int i = 0; i < meta.Chunks; i++)
            {
                string suffix = i == 0 ? ".bin" : $".{i}.bin";
                string binPath = Path.Combine(modelsDirectory, modelName + suffix);
                if (!File.Exists(binPath))
                {
                    throw new FileNotFoundException($"Missing VAT binary chunk: {binPath}");
                }
                byte[] chunk = File.ReadAllBytes(binPath);
                chunks.Add(chunk);
                totalBytes += chunk.Length;
            }

            byte[] merged = chunks.Count == 1 ? chunks[0] : new byte[totalBytes];
            if (chunks.Count > 1)
            {
                int pos = 0;
                for (int i = 0; i < chunks.Count; i++)
                {
                    Buffer.BlockCopy(chunks[i], 0, merged, pos, chunks[i].Length);
                    pos += chunks[i].Length;
                }
            }

            return DecodeBinary(modelName, meta, merged, decodeAllFrames);
        }

        public static DecodedVatModel DecodeBinary(string modelName, VatModelMetadata meta, byte[] bin, bool decodeAllFrames = true)
        {
            int vCount = meta.VertexCount;
            int texelsPerFrame = meta.TextureWidth * meta.RowsPerFrame;
            int totalTexels = texelsPerFrame * meta.TotalFrames;

            var model = new DecodedVatModel
            {
                Name = modelName,
                Meta = meta,
                RestPositions = new Vec3[vCount],
                RestNormals = new Vec3[vCount],
                VertexColors = new ColorRgb[vCount],
                TintWeights = new float[vCount],
                PartIds = new byte[vCount],
                GroupIds = new byte[vCount],
                Uvs = new float[vCount * 2],
                Indices = new int[meta.IndexCount]
            };

            int idxOff = RequireOffset(meta, "idx");
            int colOff = RequireOffset(meta, "col");
            int tintOff = RequireOffset(meta, "tint");
            int partOff = RequireOffset(meta, "part");
            bool hasGroup = meta.Offsets.TryGetValue("group", out int groupOff);
            bool hasUv = meta.Offsets.TryGetValue("uv", out int uvOff);

            if (idxOff + meta.IndexCount * 4 > bin.Length)
            {
                throw new InvalidDataException($"{modelName}: index buffer out of bounds.");
            }

            // Convert right-handed Three.js triangle winding to left-handed Unity (flip i1 <-> i2)
            for (int t = 0; t + 2 < meta.IndexCount; t += 3)
            {
                uint i0 = ReadUInt32(bin, idxOff + t * 4);
                uint i1 = ReadUInt32(bin, idxOff + (t + 1) * 4);
                uint i2 = ReadUInt32(bin, idxOff + (t + 2) * 4);
                if (i0 >= vCount || i1 >= vCount || i2 >= vCount)
                {
                    throw new InvalidDataException($"{modelName}: vertex index out of range at triangle {t / 3}.");
                }
                model.Indices[t] = (int)i0;
                model.Indices[t + 1] = (int)i2;
                model.Indices[t + 2] = (int)i1;
            }

            // Colors (sRGB byte -> linear float)
            for (int i = 0; i < vCount; i++)
            {
                int c = colOff + i * 3;
                model.VertexColors[i] = new ColorRgb(
                    SrgbToLinear(bin[c] / 255f),
                    SrgbToLinear(bin[c + 1] / 255f),
                    SrgbToLinear(bin[c + 2] / 255f));
                model.TintWeights[i] = bin[tintOff + i];
                model.PartIds[i] = bin[partOff + i];
                model.GroupIds[i] = hasGroup ? bin[groupOff + i] : (byte)0;
            }

            if (hasUv && uvOff + vCount * 8 <= bin.Length)
            {
                for (int i = 0; i < vCount * 2; i++)
                {
                    model.Uvs[i] = ReadFloat32(bin, uvOff + i * 4);
                }
            }

            int framesToDecode = decodeAllFrames ? meta.TotalFrames : 1;
            int outLen = vCount * framesToDecode;
            model.FramePositions = new Vec3[outLen];
            model.FrameNormals = new Vec3[outLen];

            if (meta.IsPacked)
            {
                int pkOff = RequireOffset(meta, "pk");
                long needed = (long)pkOff + (long)totalTexels * 8L;
                if (needed > bin.Length)
                {
                    throw new InvalidDataException($"{modelName}: packed VAT buffer truncated ({bin.Length} < {needed}).");
                }

                for (int f = 0; f < framesToDecode; f++)
                {
                    int frameTexelBase = f * texelsPerFrame;
                    int outBase = f * vCount;
                    for (int v = 0; v < vCount; v++)
                    {
                        int texel = frameTexelBase + v;
                        int bytePos = pkOff + texel * 8;
                        uint p = ReadUInt32(bin, bytePos);
                        uint q = ReadUInt32(bin, bytePos + 4);

                        float px = meta.PackMin.X + ((p & 2047u) / 2047f) * meta.PackSize.X;
                        float py = meta.PackMin.Y + (((p >> 11) & 2047u) / 2047f) * meta.PackSize.Y;
                        float pz = meta.PackMin.Z + ((p >> 22) / 1023f) * meta.PackSize.Z;
                        // Mirror Z for Unity left-handedness
                        var pos = new Vec3(px, py, -pz);

                        float ex = ((q & 65535u) / 65535f) * 2f - 1f;
                        float ey = ((q >> 16) / 65535f) * 2f - 1f;
                        float ez = 1f - Math.Abs(ex) - Math.Abs(ey);
                        float t = Math.Max(-ez, 0f);
                        ex += ex >= 0f ? -t : t;
                        ey += ey >= 0f ? -t : t;
                        var n = new Vec3(ex, ey, -ez).Normalized;

                        model.FramePositions[outBase + v] = pos;
                        model.FrameNormals[outBase + v] = n;
                    }
                }
            }
            else
            {
                int vatOff = RequireOffset(meta, "vat");
                long neededVat = (long)vatOff + (long)totalTexels * 8L;
                if (neededVat > bin.Length)
                {
                    throw new InvalidDataException($"{modelName}: unpacked VAT buffer truncated.");
                }
                bool hasNvat = meta.Offsets.TryGetValue("nvat", out int nvatOff) &&
                               (long)nvatOff + (long)totalTexels * 4L <= bin.Length;

                for (int f = 0; f < framesToDecode; f++)
                {
                    int frameTexelBase = f * texelsPerFrame;
                    int outBase = f * vCount;
                    for (int v = 0; v < vCount; v++)
                    {
                        int texel = frameTexelBase + v;
                        int vPos = vatOff + texel * 8;
                        float px = HalfToFloat(ReadUInt16(bin, vPos));
                        float py = HalfToFloat(ReadUInt16(bin, vPos + 2));
                        float pz = HalfToFloat(ReadUInt16(bin, vPos + 4));
                        model.FramePositions[outBase + v] = new Vec3(px, py, -pz);

                        if (hasNvat)
                        {
                            int nPos = nvatOff + texel * 4;
                            float nx = (bin[nPos] / 255f) * 2f - 1f;
                            float ny = (bin[nPos + 1] / 255f) * 2f - 1f;
                            float nz = (bin[nPos + 2] / 255f) * 2f - 1f;
                            model.FrameNormals[outBase + v] = new Vec3(nx, ny, -nz).Normalized;
                        }
                        else
                        {
                            model.FrameNormals[outBase + v] = new Vec3(0f, 1f, 0f);
                        }
                    }
                }

                if (!hasNvat)
                {
                    ComputeSmoothNormalsForFrame(model.Indices, model.FramePositions, 0, vCount, model.FrameNormals);
                }
            }

            Array.Copy(model.FramePositions, 0, model.RestPositions, 0, vCount);
            Array.Copy(model.FrameNormals, 0, model.RestNormals, 0, vCount);
            return model;
        }

        public static List<DecodedGibChunk> ParseGibs(string jsonText)
        {
            var list = MiniJson.ParseArray(jsonText);
            var result = new List<DecodedGibChunk>(list.Count);
            foreach (object obj in list)
            {
                if (!(obj is Dictionary<string, object> dict)) continue;
                int count = GetInt(dict, "count", 0);
                int g = GetInt(dict, "g", 0);
                Vec3 center = ReadVec3(dict, "center");
                center = new Vec3(center.X, center.Y, -center.Z);

                byte[] posBytes = Convert.FromBase64String(GetString(dict, "pos", ""));
                byte[] colBytes = Convert.FromBase64String(GetString(dict, "col", ""));
                string tintStr = GetString(dict, "tint", "");
                byte[] tintBytes = string.IsNullOrEmpty(tintStr) ? Array.Empty<byte>() : Convert.FromBase64String(tintStr);

                var positions = new Vec3[count];
                var colors = new ColorRgb[count];
                var tints = new float[count];

                for (int i = 0; i < count; i++)
                {
                    float px = ReadFloat32(posBytes, i * 12);
                    float py = ReadFloat32(posBytes, i * 12 + 4);
                    float pz = ReadFloat32(posBytes, i * 12 + 8);
                    positions[i] = new Vec3(px, py, -pz);

                    colors[i] = new ColorRgb(
                        SrgbToLinear(colBytes[i * 3] / 255f),
                        SrgbToLinear(colBytes[i * 3 + 1] / 255f),
                        SrgbToLinear(colBytes[i * 3 + 2] / 255f));
                    tints[i] = i < tintBytes.Length ? tintBytes[i] : 0f;
                }

                // Flip winding for non-indexed triangles after Z mirror
                for (int t = 0; t + 2 < count; t += 3)
                {
                    Vec3 tmpP = positions[t + 1];
                    positions[t + 1] = positions[t + 2];
                    positions[t + 2] = tmpP;

                    ColorRgb tmpC = colors[t + 1];
                    colors[t + 1] = colors[t + 2];
                    colors[t + 2] = tmpC;

                    float tmpT = tints[t + 1];
                    tints[t + 1] = tints[t + 2];
                    tints[t + 2] = tmpT;
                }

                result.Add(new DecodedGibChunk
                {
                    GroupId = g,
                    Center = center,
                    Positions = positions,
                    Colors = colors,
                    TintWeights = tints
                });
            }
            return result;
        }

        private static void ComputeSmoothNormalsForFrame(int[] indices, Vec3[] pos, int posOffset, int vCount, Vec3[] normalsOut)
        {
            for (int i = 0; i < vCount; i++) normalsOut[posOffset + i] = Vec3.Zero;
            for (int t = 0; t + 2 < indices.Length; t += 3)
            {
                int a = indices[t];
                int b = indices[t + 1];
                int c = indices[t + 2];
                Vec3 p0 = pos[posOffset + a];
                Vec3 e1 = pos[posOffset + b] - p0;
                Vec3 e2 = pos[posOffset + c] - p0;
                var n = new Vec3(
                    e1.Y * e2.Z - e1.Z * e2.Y,
                    e1.Z * e2.X - e1.X * e2.Z,
                    e1.X * e2.Y - e1.Y * e2.X);
                normalsOut[posOffset + a] += n;
                normalsOut[posOffset + b] += n;
                normalsOut[posOffset + c] += n;
            }
            for (int i = 0; i < vCount; i++)
            {
                normalsOut[posOffset + i] = normalsOut[posOffset + i].Normalized;
            }
        }

        private static int RequireOffset(VatModelMetadata meta, string key)
        {
            if (!meta.Offsets.TryGetValue(key, out int val))
            {
                throw new InvalidDataException($"VAT metadata missing required offset '{key}'.");
            }
            return val;
        }

        private static float SrgbToLinear(float c) => c <= 0.04045f ? c / 12.92f : (float)Math.Pow((c + 0.055) / 1.055, 2.4);

        private static ushort ReadUInt16(byte[] b, int o) => (ushort)(b[o] | (b[o + 1] << 8));
        private static uint ReadUInt32(byte[] b, int o) => (uint)(b[o] | (b[o + 1] << 8) | (b[o + 2] << 16) | (b[o + 3] << 24));
        private static float ReadFloat32(byte[] b, int o) => BitConverter.ToSingle(b, o);

        public static float HalfToFloat(ushort h)
        {
            uint sign = (uint)(h & 0x8000) << 16;
            uint exp = (uint)(h & 0x7C00) >> 10;
            uint mant = (uint)(h & 0x03FF);
            if (exp == 0)
            {
                if (mant == 0) return BitConverter.ToSingle(BitConverter.GetBytes(sign), 0);
                while ((mant & 0x0400) == 0) { mant <<= 1; exp--; }
                exp++;
                mant &= ~0x0400u;
            }
            else if (exp == 31)
            {
                uint inf = sign | 0x7F800000u | (mant << 13);
                return BitConverter.ToSingle(BitConverter.GetBytes(inf), 0);
            }
            uint bits = sign | ((exp + 112u) << 23) | (mant << 13);
            return BitConverter.ToSingle(BitConverter.GetBytes(bits), 0);
        }

        private static int GetInt(Dictionary<string, object> d, string k, int def) =>
            d.TryGetValue(k, out object v) && v != null ? Convert.ToInt32(v, CultureInfo.InvariantCulture) : def;

        private static float GetFloat(Dictionary<string, object> d, string k, float def) =>
            d.TryGetValue(k, out object v) && v != null ? Convert.ToSingle(v, CultureInfo.InvariantCulture) : def;

        private static bool GetBool(Dictionary<string, object> d, string k, bool def) =>
            d.TryGetValue(k, out object v) && v is bool b ? b : def;

        private static string GetString(Dictionary<string, object> d, string k, string def) =>
            d.TryGetValue(k, out object v) && v is string s ? s : def;

        private static Vec3 ReadVec3(Dictionary<string, object> d, string k)
        {
            if (d.TryGetValue(k, out object v) && v is List<object> arr && arr.Count >= 3)
            {
                return new Vec3(
                    Convert.ToSingle(arr[0], CultureInfo.InvariantCulture),
                    Convert.ToSingle(arr[1], CultureInfo.InvariantCulture),
                    Convert.ToSingle(arr[2], CultureInfo.InvariantCulture));
            }
            return Vec3.Zero;
        }

        private sealed class MiniJson
        {
            private readonly string _s;
            private int _i;

            private MiniJson(string s) { _s = s; }

            public static Dictionary<string, object> ParseObject(string s)
            {
                var p = new MiniJson(s);
                p.SkipWs();
                return p.ReadObject();
            }

            public static List<object> ParseArray(string s)
            {
                var p = new MiniJson(s);
                p.SkipWs();
                return p.ReadArray();
            }

            private void SkipWs()
            {
                while (_i < _s.Length && char.IsWhiteSpace(_s[_i])) _i++;
            }

            private object ReadValue()
            {
                SkipWs();
                if (_i >= _s.Length) return null;
                char c = _s[_i];
                if (c == '{') return ReadObject();
                if (c == '[') return ReadArray();
                if (c == '"') return ReadString();
                if (c == 't') { _i += 4; return true; }
                if (c == 'f') { _i += 5; return false; }
                if (c == 'n') { _i += 4; return null; }
                return ReadNumber();
            }

            private Dictionary<string, object> ReadObject()
            {
                var dict = new Dictionary<string, object>(StringComparer.Ordinal);
                _i++; // '{'
                while (_i < _s.Length)
                {
                    SkipWs();
                    if (_s[_i] == '}') { _i++; return dict; }
                    string key = ReadString();
                    SkipWs();
                    if (_i < _s.Length && _s[_i] == ':') _i++;
                    dict[key] = ReadValue();
                    SkipWs();
                    if (_i < _s.Length && _s[_i] == ',') _i++;
                }
                return dict;
            }

            private List<object> ReadArray()
            {
                var list = new List<object>();
                _i++; // '['
                while (_i < _s.Length)
                {
                    SkipWs();
                    if (_s[_i] == ']') { _i++; return list; }
                    list.Add(ReadValue());
                    SkipWs();
                    if (_i < _s.Length && _s[_i] == ',') _i++;
                }
                return list;
            }

            private string ReadString()
            {
                _i++; // '"'
                var sb = new StringBuilder();
                while (_i < _s.Length)
                {
                    char c = _s[_i++];
                    if (c == '"') return sb.ToString();
                    if (c == '\\' && _i < _s.Length)
                    {
                        char e = _s[_i++];
                        switch (e)
                        {
                            case '"': sb.Append('"'); break;
                            case '\\': sb.Append('\\'); break;
                            case '/': sb.Append('/'); break;
                            case 'n': sb.Append('\n'); break;
                            case 'r': sb.Append('\r'); break;
                            case 't': sb.Append('\t'); break;
                            case 'u':
                                if (_i + 4 <= _s.Length)
                                {
                                    sb.Append((char)Convert.ToInt32(_s.Substring(_i, 4), 16));
                                    _i += 4;
                                }
                                break;
                            default: sb.Append(e); break;
                        }
                    }
                    else
                    {
                        sb.Append(c);
                    }
                }
                return sb.ToString();
            }

            private object ReadNumber()
            {
                int start = _i;
                bool isFloat = false;
                while (_i < _s.Length)
                {
                    char c = _s[_i];
                    if (c == '.' || c == 'e' || c == 'E') isFloat = true;
                    if (!char.IsDigit(c) && c != '-' && c != '+' && c != '.' && c != 'e' && c != 'E') break;
                    _i++;
                }
                string sub = _s.Substring(start, _i - start);
                if (!isFloat && long.TryParse(sub, NumberStyles.Integer, CultureInfo.InvariantCulture, out long l))
                {
                    if (l >= int.MinValue && l <= int.MaxValue) return (int)l;
                    return l;
                }
                return double.Parse(sub, NumberStyles.Float, CultureInfo.InvariantCulture);
            }
        }
    }
}
