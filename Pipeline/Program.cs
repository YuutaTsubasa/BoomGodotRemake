using Boom.Pipeline;

const string TITLE = "--title";
if (args is [TITLE, var recipe, var archive, var output])
{
    TitleArchive.Export(recipe, archive, output);
    return;
}

const string ASSETS = "Assets", PATTERN = "*.asset.json";
Array.ForEach(Directory.GetFiles(ASSETS, PATTERN), Converter.Build);
