// Tup parkuru: CodeWalker XML -> .ydr, sonra geri okuyup dogrulama
using System.Globalization; using System.Xml; using CodeWalker.GameFiles;
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
int hata = 0; void H(string s) { hata++; Console.WriteLine("HATA " + s); }
Directory.CreateDirectory(args[1]);
foreach (var f in Directory.GetFiles(args[0], "*.ydr.xml")) {
  var ad = Path.GetFileName(f)[..^4]; var d = new XmlDocument(); d.Load(f);
  var b = XmlMeta.GetYdrData(d, f[..^".ydr.xml".Length]);
  File.WriteAllBytes(Path.Combine(args[1], ad), b);
  if (BitConverter.ToUInt32(b, 0) != 0x37435352 || BitConverter.ToUInt32(b, 4) != 165) H("baslik " + ad);
  var y = new YdrFile(); y.Load(b); var dr = y.Drawable; long u = 0;
  foreach (var m in dr.DrawableModels.High) foreach (var g in m.Geometries) { u += g.IndicesCount / 3; if (g.Shader == null || g.VertexData.VertexCount == 0) H("geometri " + ad); if (g.IndexBuffer.Indices.Max() >= g.VertexData.VertexCount) H("indis " + ad); }
  var tx = dr.ShaderGroup.TextureDictionary?.Textures?.data_items ?? Array.Empty<Texture>(); foreach (var t in tx) if (t.Data?.FullData == null || t.Data.FullData.Length < 1000) H("doku " + t.Name);
  var ta = tx.Select(t => (uint)t.NameHash).ToHashSet(); foreach (var sh in dr.ShaderGroup.Shaders.data_items) foreach (var p in sh.ParametersList.Parameters) if (p.Data is TextureBase t && !ta.Contains(t.NameHash)) H("doku eksik " + t.Name);
  if (dr.Bound is not BoundComposite c) { H("carpisma yok " + ad); continue; }
  foreach (var k in c.Children.data_items) { var g = (BoundBVH)k; if (g.BVH == null || g.PolygonsCount == 0) H("bvh " + ad);
    Console.WriteLine($"{ad}: {b.Length / 1024} KB, {u} ucgen, {tx.Length} doku, carpisma {g.PolygonsCount} yuz, kutu {g.BoxMin} .. {g.BoxMax}, bayrak {c.ChildrenFlags1?.Length}"); }
}
Console.WriteLine("HATA SAYISI " + hata); return hata;
