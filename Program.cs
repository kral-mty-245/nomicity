// CodeWalker XML -> oyunun ikili dosyalari -> sifresiz RPF7, sonra geri okuyup dogrulama
using System.Collections.Concurrent; using System.Globalization; using System.Xml; using CodeWalker.GameFiles;
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
string kok = Path.GetFullPath(args[0]), cik = Path.GetFullPath(args[1]);
if (Directory.Exists(cik) && Directory.EnumerateFileSystemEntries(cik).Any()) { Console.WriteLine("HATA cikis klasoru bos degil: " + cik); return 2; }
Directory.CreateDirectory(cik);
var hata = new ConcurrentBag<string>(); var sw = System.Diagnostics.Stopwatch.StartNew();
XmlDocument Oku(string f) { var d = new XmlDocument(); d.Load(f); return d; }
byte[] Cevir(string f) {
  var d = Oku(f); var n = Path.GetFileName(f);
  if (n.EndsWith(".ydr.xml")) return XmlMeta.GetYdrData(d, "");
  if (n.EndsWith(".ybn.xml")) return XmlMeta.GetYbnData(d);
  if (n.EndsWith(".ytd.xml")) return XmlMeta.GetYtdData(d, f[..^".ytd.xml".Length]);
  if (n.EndsWith(".ymf.xml")) return XmlMeta.GetPSOData(d);
  return XmlMeta.GetRSCData(d);
}
var paketler = new (string rpf, string[] kl)[] { ("nomicity_metadata.rpf", new[]{"meta"}), ("nomicity_col.rpf", new[]{"ybn"}), ("nomicity_txd.rpf", new[]{"ytd"}), ("nomicity_mdl.rpf", new[]{"ydr"}) };
foreach (var (rpf, kl) in paketler) {
  var dos = kl.SelectMany(k => Directory.GetFiles(Path.Combine(kok, k), "*.xml")).OrderBy(x => x, StringComparer.Ordinal).ToArray();
  var sonuc = new ConcurrentDictionary<string, byte[]>();
  Parallel.ForEach(dos, new ParallelOptions { MaxDegreeOfParallelism = 6 }, f => {
    try { var b = Cevir(f); if (b == null || b.Length < 16) hata.Add("bos " + f); else sonuc[Path.GetFileName(f)[..^4]] = b; }
    catch (Exception e) { hata.Add(Path.GetFileName(f) + ": " + e.GetType().Name + " " + e.Message + " " + e.StackTrace?.Split('\n').FirstOrDefault()); }
  });
  var r = RpfFile.CreateNew(cik, rpf, RpfEncryption.OPEN);
  foreach (var k in sonuc.Keys.OrderBy(x => x, StringComparer.Ordinal)) RpfFile.CreateFile(r.Root, k, sonuc[k], true);
  Console.WriteLine($"{rpf}: {sonuc.Count}/{dos.Length} dosya, {new FileInfo(Path.Combine(cik, rpf)).Length / 1e6:F1} MB, en buyuk {sonuc.MaxBy(x => x.Value.Length).Key} {sonuc.Max(x => x.Value.Length) / 1e6:F2} MB [{sw.Elapsed.TotalSeconds:F0}s]");
}
// ---- dogrulama: arsivden geri oku
int ydr = 0, ybn = 0, ytd = 0, ymap = 0, ent = 0, arkt = 0, diger = 0; long ucgen = 0, cucgen = 0, doku = 0; double vram = 0;
var ark = new HashSet<uint>(); var entAd = new HashSet<uint>(); var mdl = new HashSet<uint>(); var tx = new Dictionary<uint, HashSet<uint>>(); var kul = new Dictionary<uint, HashSet<uint>>(); var atxd = new Dictionary<uint, uint>(); var yad = new HashSet<uint>(); var bag = new HashSet<uint>();
foreach (var (rpf, _) in paketler) {
  var p = Path.Combine(cik, rpf); var bas = new byte[16]; using (var fs = File.OpenRead(p)) fs.ReadExactly(bas);
  Console.WriteLine($"{rpf} baslik {System.Text.Encoding.ASCII.GetString(bas, 0, 4)} sifre {System.Text.Encoding.ASCII.GetString(bas, 12, 4)}");
  var r = new RpfFile(p, rpf); r.ScanStructure(_ => {}, e => hata.Add(rpf + " tarama " + e));
  foreach (var e in r.AllEntries.OfType<RpfFileEntry>()) {
    try {
      var d = r.ExtractFile(e); if (d == null) { hata.Add("okunamadi " + e.Name); continue; }
      var ad = JenkHash.GenHash(Path.GetFileNameWithoutExtension(e.NameLower));
      if (e is RpfResourceFileEntry re) vram = Math.Max(vram, (re.SystemSize + (double)re.GraphicsSize) / 1e6);
      if (e.NameLower.EndsWith(".ydr")) { var y = RpfFile.GetFile<YdrFile>(e, d); ydr++; mdl.Add(ad); var dr = y.Drawable;
        foreach (var m in dr.DrawableModels.High) foreach (var g in m.Geometries) { ucgen += g.IndicesCount / 3; if (g.VertexData == null || g.VertexData.VertexCount == 0 || g.VertexData.VertexCount > 65535) hata.Add("kose sayisi " + e.Name); if (g.IndexBuffer.Indices.Max() >= g.VertexData.VertexCount) hata.Add("indis tasmasi " + e.Name); if (g.Shader == null) hata.Add("shader yok " + e.Name); }
        var s = kul[ad] = new(); foreach (var sh in dr.ShaderGroup.Shaders.data_items) foreach (var q in sh.ParametersList.Parameters) if (q.Data is TextureBase t && t.NameHash != 0) s.Add(t.NameHash); }
      else if (e.NameLower.EndsWith(".ybn")) { var y = RpfFile.GetFile<YbnFile>(e, d); ybn++; foreach (var c in ((BoundComposite)y.Bounds).Children.data_items) { var g = (BoundBVH)c; cucgen += g.PolygonsCount; if (g.BVH == null) hata.Add("bvh yok " + e.Name); } }
      else if (e.NameLower.EndsWith(".ytd")) { var y = RpfFile.GetFile<YtdFile>(e, d); ytd++; tx[ad] = y.TextureDict.Textures.data_items.Select(t => (uint)t.NameHash).ToHashSet(); doku += y.TextureDict.Textures.data_items.Length; foreach (var t in y.TextureDict.Textures.data_items) if (t.Levels < 3 || t.Data?.FullData == null) hata.Add("doku bos " + t.Name); }
      else if (e.NameLower.EndsWith(".ymap")) { var y = RpfFile.GetFile<YmapFile>(e, d); ymap++; yad.Add(ad); ent += y.AllEntities?.Length ?? 0; foreach (var q in y.AllEntities ?? Array.Empty<YmapEntityDef>()) entAd.Add(q.CEntityDef.archetypeName); if (y.CMapData.streamingExtentsMin.X >= y.CMapData.streamingExtentsMax.X) hata.Add("sinir " + e.Name); }
      else if (e.NameLower.EndsWith(".ytyp")) { var y = RpfFile.GetFile<YtypFile>(e, d); foreach (var a in y.AllArchetypes) { arkt++; ark.Add(a.Hash); atxd[a.Hash] = a.TextureDict; } }
      else if (e.NameLower.EndsWith(".ymf")) { var y = RpfFile.GetFile<YmfFile>(e, d); diger++; foreach (var q in y.imapDependencies2 ?? Array.Empty<YmfImapDependency2>()) { bag.Add(q.Dep.imapName); if (q.itypDepArray == null || q.itypDepArray.Length != 1) hata.Add("ityp bagi yok " + q.Dep.imapName); }; }
      else hata.Add("bilinmeyen " + e.Name);
    } catch (Exception x) { hata.Add("geri okuma " + e.Name + ": " + x.GetType().Name + " " + x.Message); }
  }
}
foreach (var a in entAd.Where(a => !ark.Contains(a))) hata.Add("arketip yok " + a);
foreach (var a in ark.Where(a => !mdl.Contains(a))) hata.Add("model yok " + a);
foreach (var y in yad.Where(y => !bag.Contains(y))) hata.Add("manifest eksik " + y);
foreach (var (m, s) in kul) if (!atxd.TryGetValue(m, out var t) || !tx.TryGetValue(t, out var v)) hata.Add("txd yok " + m); else foreach (var q in s.Where(q => !v.Contains(q))) hata.Add($"doku yok model {m} doku {q}");
Console.WriteLine($"DOGRULAMA ydr {ydr} ({ucgen:N0} ucgen) ybn {ybn} ({cucgen:N0} yuzey) ytd {ytd} ({doku} doku) ymap {ymap} ({ent:N0} nesne) arketip {arkt} manifest {bag.Count} en buyuk bellek {vram:F1} MB [{sw.Elapsed.TotalSeconds:F0}s]");
Console.WriteLine("HATA SAYISI " + hata.Count); foreach (var h in hata.Take(25)) Console.WriteLine("  " + h);
return hata.IsEmpty ? 0 : 1;
