using Boom.Pipeline;

const string ASSETS = "Assets", PATTERN = "*.asset.json";
Array.ForEach(Directory.GetFiles(ASSETS, PATTERN), Converter.Build);
