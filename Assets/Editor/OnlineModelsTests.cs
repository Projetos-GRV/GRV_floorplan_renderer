using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

public class OnlineModelsTests
{
    [Test]
    public void PolyHavenMatchesEveryTermSkipsHeavyModelsAndSortsByDownloads()
    {
        JObject index = JObject.Parse(@"{
            'ArmChair_01': { 'name': 'Arm Chair 01', 'tags': ['chair', 'wood'], 'categories': ['furniture'], 'polycount': 5626, 'download_count': 10, 'authors': { 'Kirill': 'All' } },
            'OfficeChair_01': { 'name': 'Office Chair', 'tags': ['chair'], 'categories': ['furniture'], 'polycount': 9000, 'download_count': 50, 'authors': {} },
            'Statue_01': { 'name': 'Wooden Chair Statue', 'tags': [], 'categories': [], 'polycount': 900000, 'download_count': 99 },
            'Barrel_01': { 'name': 'Barrel', 'tags': ['wood'], 'categories': ['containers'], 'polycount': 2682 }
        }");

        var chairs = OnlineModels.MatchPolyHaven(index, "Chair", 9);
        CollectionAssert.AreEqual(new[] { "OfficeChair_01", "ArmChair_01" }, chairs.Select(m => m.Id));
        Assert.AreEqual(("Arm Chair 01", "Kirill", "CC0", "ext:polyhaven:ArmChair_01"), (chairs[1].Title, chairs[1].Author, chairs[1].License, chairs[1].Key));

        CollectionAssert.AreEqual(new[] { "ArmChair_01" }, OnlineModels.MatchPolyHaven(index, "wood chair", 9).Select(m => m.Id));
        Assert.AreEqual(1, OnlineModels.MatchPolyHaven(index, "chair", 1).Count);
    }

    [Test]
    public void PolyPizzaResultsWithoutDownloadAreSkipped()
    {
        var models = OnlineModels.ParsePolyPizza(@"{ 'cursor': null, 'results': [
            { 'ID': 'abc', 'Title': 'Sofa', 'Creator': { 'Username': 'ana' }, 'Licence': 'CC-BY 4.0', 'Thumbnail': 't.jpg', 'Download': 'https://x/abc.glb' },
            { 'ID': 'def', 'Title': 'Broken' }
        ] }");
        Assert.AreEqual(1, models.Count);
        Assert.AreEqual(("ext:polypizza:abc", "ana", "CC-BY 4.0", "https://x/abc.glb"), (models[0].Key, models[0].Author, models[0].License, models[0].DownloadUrl));
        Assert.AreEqual(0, OnlineModels.ParsePolyPizza("{}").Count);
    }

    [Test]
    public void PolyHavenFilesTakeThe1kGltfAndRejectPathsOutsideTheFolder()
    {
        JObject files = JObject.Parse(@"{ 'gltf': { '1k': { 'gltf': { 'url': 'https://x/A_1k.gltf', 'include': {
            'A.bin': { 'url': 'https://x/A.bin' }, 'textures/A_diff_1k.jpg': { 'url': 'https://x/d.jpg' } } } } } }");
        var (url, includes) = OnlineModels.PolyHavenGltf(files);
        Assert.AreEqual("https://x/A_1k.gltf", url);
        CollectionAssert.AreEquivalent(new[] { "A.bin", "textures/A_diff_1k.jpg" }, includes.Keys);

        JObject evil = JObject.Parse(@"{ 'gltf': { '1k': { 'gltf': { 'url': 'u', 'include': { '../../index.json': { 'url': 'x' } } } } } }");
        Assert.Throws<OnlineModelException>(() => OnlineModels.PolyHavenGltf(evil));
        Assert.Throws<OnlineModelException>(() => OnlineModels.PolyHavenGltf(new JObject()));
    }

    [Test]
    public void OnlyPolyPizzaModelsOutOfRangeAreScaledToOneMeter()
    {
        Assert.AreEqual(new Vector3(0.8f, 1f, 0.5f), ModelLibrary.DefaultSize(new Vector3(8, 10, 5), OnlineModels.PolyPizza));
        Assert.AreEqual(new Vector3(0.5f, 0.9f, 0.5f), ModelLibrary.DefaultSize(new Vector3(0.5f, 0.9f, 0.5f), OnlineModels.PolyPizza));
        Assert.AreEqual(new Vector3(8, 10, 5), ModelLibrary.DefaultSize(new Vector3(8, 10, 5), OnlineModels.PolyHaven));
    }

    [Test]
    public void ImportedModelIndexRoundTripsThroughJson()
    {
        var models = new System.Collections.Generic.List<ImportedModel>
        {
            new() { key = "ext:polyhaven:A", label = "A", author = "Ana", license = "CC0", width = 0.5f, height = 0.9f, depth = 0.4f },
        };
        string json = Newtonsoft.Json.JsonConvert.SerializeObject(models);
        StringAssert.DoesNotContain("Credit", json);
        var back = Newtonsoft.Json.JsonConvert.DeserializeObject<System.Collections.Generic.List<ImportedModel>>(json);
        Assert.AreEqual(new Vector3(0.5f, 0.9f, 0.4f), back[0].Size);
        Assert.AreEqual("Ana, CC0", back[0].Credit);
    }
}
