using Boom.Pipeline;

const string DEVICE_INPUT = "private/devices", DEVICE_OUTPUT = "Game/Generated/Stages/Devices";
const string DEVICES = "--devices", DEVICE_RECIPES = "Assets/Devices", CRYSTAL_DEVICE = "--sc-device";
if (args is [DEVICES])
{
    PrepareDevices();
    return;
}

if (args is [CRYSTAL_DEVICE, var deviceReference, var deviceArchive, var deviceOutput])
{
    var deviceRecipe = DeviceRecipe.Load(deviceReference);
    var glb = CrystalDevice.Extract(File.ReadAllBytes(deviceArchive), deviceRecipe);
    if (Path.GetDirectoryName(deviceOutput) is { Length: > 0 } folder)
        Directory.CreateDirectory(folder);

    File.WriteAllBytes(deviceOutput, glb);
    return;
}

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
PrepareDevices();

static void PrepareDevices() => Array.ForEach(Directory.GetFiles(DEVICE_RECIPES, PATTERN),
    reference => DeviceAsset.Build(reference, DEVICE_INPUT, DEVICE_OUTPUT));
