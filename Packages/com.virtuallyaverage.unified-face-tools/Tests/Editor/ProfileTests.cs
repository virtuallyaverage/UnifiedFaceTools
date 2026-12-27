using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace UnifiedFaceTools.Editor.Tests
{
    public class ProfileTests
    {
        GameObject holder;
        ArkitToUnifiedConverter converter;

        [SetUp]
        public void SetUp()
        {
            holder = new GameObject("Converter");
            converter = holder.AddComponent<ArkitToUnifiedConverter>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(holder);
        }

        static string Minimal(string body = "") =>
            "{ \"type\": \"" + ConverterProfile.TypeId + "\", \"format\": 1" + (body.Length > 0 ? ", " + body : "") + " }";

        void Fill()
        {
            converter.meshes.Add("Body");
            converter.meshes.Add("Armature/Head/Face");
            converter.splitSides = false;
            converter.splitLips = false;
            converter.blendWidth = 0.0125f;
            converter.leftDirection = LeftDirection.PositiveX;
            converter.overrideCenter = true;
            converter.centerX = -0.003f;
            converter.upperLipReferences.Add("upper_lip");
            converter.lowerLipReferences.Add("lower_lip");
            converter.overrides.Add(new KeyOverrideEntry { key = "CheekSuckLeft", source = "cheek_suck", multiplier = 0.8f, splitSide = false });
            converter.overrides.Add(new KeyOverrideEntry { key = "JawOpen", skip = true });
        }

        [Test]
        public void A_profile_gives_the_same_settings_back_on_another_converter()
        {
            Fill();
            var json = ProfileIO.ToJson(ProfileIO.Capture(converter, "My avatar"));

            var otherHolder = new GameObject("Other");
            var other = otherHolder.AddComponent<ArkitToUnifiedConverter>();
            var read = ProfileIO.Read(json);
            Assert.That(read.Ok, Is.True, read.Error);
            Assert.That(read.Warnings, Is.Empty);
            ProfileIO.Apply(read.Profile, other);

            Assert.That(read.Profile.label, Is.EqualTo("My avatar"));
            Assert.That(other.meshes, Is.EqualTo(converter.meshes));
            Assert.That(other.splitSides, Is.False);
            Assert.That(other.splitLips, Is.False);
            Assert.That(other.blendWidth, Is.EqualTo(0.0125f));
            Assert.That(other.leftDirection, Is.EqualTo(LeftDirection.PositiveX));
            Assert.That(other.overrideCenter, Is.True);
            Assert.That(other.centerX, Is.EqualTo(-0.003f));
            Assert.That(other.upperLipReferences, Is.EqualTo(new[] { "upper_lip" }));
            Assert.That(other.lowerLipReferences, Is.EqualTo(new[] { "lower_lip" }));
            // A source that is not set is null in code and empty in a file. Both mean automatic.
            Assert.That(other.overrides.Select(o => (o.key, o.source ?? "", o.multiplier, o.splitSide, o.skip)).ToList(),
                Is.EqualTo(converter.overrides.Select(o => (o.key, o.source ?? "", o.multiplier, o.splitSide, o.skip)).ToList()));
            // The copies are independent of the first converter
            Assert.That(other.overrides[0], Is.Not.SameAs(converter.overrides[0]));
            Object.DestroyImmediate(otherHolder);
        }

        [Test]
        public void The_text_has_the_format_and_names_and_nothing_of_the_project()
        {
            Fill();
            var json = ProfileIO.ToJson(ProfileIO.Capture(converter, "My avatar"));

            Assert.That(json, Does.Contain("\"type\": \"UnifiedFaceTools.ConverterProfile\""));
            Assert.That(json, Does.Contain("\"format\": 1"));
            Assert.That(json, Does.Contain("\"leftDirection\": \"PositiveX\""));
            Assert.That(json, Does.Contain("\"key\": \"CheekSuckLeft\""));
            Assert.That(json, Does.Contain("\"Armature/Head/Face\""));
            Assert.That(json, Does.Not.Contain("instanceID"));
            Assert.That(json, Does.Not.Contain("fileID"));
            Assert.That(json, Does.Not.Contain("guid"));
        }

        [Test]
        public void A_field_that_the_text_does_not_have_keeps_its_default()
        {
            var read = ProfileIO.Read(Minimal("\"overrides\": [ { \"key\": \"JawOpen\", \"skip\": true } ]"));

            Assert.That(read.Ok, Is.True, read.Error);
            Assert.That(read.Warnings, Is.Empty);
            var profile = read.Profile;
            Assert.That(profile.splitSides, Is.True);
            Assert.That(profile.splitLips, Is.True);
            Assert.That(profile.blendWidth, Is.EqualTo(0.005f));
            Assert.That(profile.leftDirection, Is.EqualTo("Automatic"));
            Assert.That(profile.meshes, Is.Empty);
            Assert.That(profile.overrides, Has.Count.EqualTo(1));
            Assert.That(profile.overrides[0].multiplier, Is.EqualTo(1f));
            Assert.That(profile.overrides[0].splitSide, Is.True);
            Assert.That(profile.overrides[0].source, Is.EqualTo(""));
        }

        [TestCase("")]
        [TestCase("   ")]
        [TestCase("this is not json")]
        [TestCase("[1, 2, 3]")]
        [TestCase("{ \"name\": \"some other json\" }")]
        [TestCase("{ \"type\": \"SomethingElse\", \"format\": 1 }")]
        public void Text_that_is_not_a_profile_is_an_error(string text)
        {
            var read = ProfileIO.Read(text);

            Assert.That(read.Ok, Is.False);
            Assert.That(read.Profile, Is.Null);
            Assert.That(read.Error, Is.Not.Empty);
        }

        [Test]
        public void A_profile_with_no_format_number_is_an_error()
        {
            var read = ProfileIO.Read("{ \"type\": \"" + ConverterProfile.TypeId + "\" }");
            Assert.That(read.Ok, Is.False);
        }

        [Test]
        public void A_profile_of_a_newer_format_is_an_error_that_names_the_version()
        {
            var read = ProfileIO.Read("{ \"type\": \"" + ConverterProfile.TypeId + "\", \"format\": 99, \"tool\": \"9.0.0\" }");

            Assert.That(read.Ok, Is.False);
            Assert.That(read.Error, Does.Contain("9.0.0"));
            Assert.That(read.Error, Does.Contain("Update"));
        }

        [Test]
        public void Values_that_are_not_valid_are_made_valid_with_a_warning()
        {
            var read = ProfileIO.Read(Minimal(
                "\"blendWidth\": -1, \"leftDirection\": \"Sideways\", \"meshes\": [\" Body \", \"\"], " +
                "\"overrides\": [ { \"key\": \"NotAKey\" }, { \"key\": \"JawOpen\" }, { \"key\": \" JawOpen \", \"skip\": true } ]"));

            Assert.That(read.Ok, Is.True, read.Error);
            Assert.That(read.Profile.blendWidth, Is.EqualTo(0f));
            Assert.That(read.Profile.leftDirection, Is.EqualTo("Automatic"));
            Assert.That(read.Profile.meshes, Is.EqualTo(new[] { "Body" }));
            // An unknown key is kept, so that the text is not lost, but it is reported
            Assert.That(read.Profile.overrides, Has.Count.EqualTo(3));
            Assert.That(read.Warnings, Has.Count.EqualTo(4));
            Assert.That(read.Warnings, Has.Some.Contains("blend width"));
            Assert.That(read.Warnings, Has.Some.Contains("Sideways"));
            Assert.That(read.Warnings, Has.Some.Contains("NotAKey"));
            Assert.That(read.Warnings, Has.Some.Contains("more than one override for 'JawOpen'"));
        }

        [Test]
        public void The_left_direction_is_read_with_no_regard_to_case()
        {
            var read = ProfileIO.Read(Minimal("\"leftDirection\": \"negativex\""));
            ProfileIO.Apply(read.Profile, converter);

            Assert.That(read.Warnings, Is.Empty);
            Assert.That(converter.leftDirection, Is.EqualTo(LeftDirection.NegativeX));
        }

        [Test]
        public void An_import_replaces_the_settings_and_does_not_add_to_them()
        {
            Fill();
            var read = ProfileIO.Read(Minimal("\"overrides\": [ { \"key\": \"TongueOut\", \"source\": \"tongue\" } ]"));

            ProfileIO.Apply(read.Profile, converter);

            Assert.That(converter.meshes, Is.Empty);
            Assert.That(converter.splitSides, Is.True);
            Assert.That(converter.overrides.Select(o => o.key), Is.EqualTo(new[] { "TongueOut" }));
        }

        [Test]
        public void Reading_text_does_not_change_a_converter()
        {
            Fill();
            var before = ProfileIO.ToJson(ProfileIO.Capture(converter, ""));

            ProfileIO.Read(Minimal("\"blendWidth\": 0.5"));
            ProfileIO.Read("not a profile");

            Assert.That(ProfileIO.ToJson(ProfileIO.Capture(converter, "")), Is.EqualTo(before));
        }
    }
}
