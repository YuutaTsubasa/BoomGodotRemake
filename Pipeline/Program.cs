using Boom.Pipeline;

const string CRYSTAL = "--sc-hero";
if (args is [CRYSTAL, var reference, var source, var destination, .. var images])
{
    var settings = CrystalRecipe.Load(reference);
    if (images.Length != settings.Textures.Length)
        throw new InvalidDataException("Missing SC character textures.");

    var rig = CrystalRig.Read(File.ReadAllBytes(source), settings);
    File.WriteAllBytes(destination, CrystalGlb.Encode(rig, Array.ConvertAll(images, File.ReadAllBytes)));
    return;
}

const string TITLE = "--title";
if (args is [TITLE, var recipe, var archive, var output])
{
    TitleArchive.Export(recipe, archive, output);
    return;
}

const string ASSETS = "Assets", PATTERN = "*.asset.json";
Array.ForEach(Directory.GetFiles(ASSETS, PATTERN), Converter.Build);
