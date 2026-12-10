using WW.Content;
using WW.Content.ExeTables;
using WW.Content.Models;
using WW.Content.Records;
using WW.Content.Saves;
using WW.Content.Textures;
using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Runner.Assets;

namespace WW.Runner.Walk;

// new: level model cache and metadata
public static partial class LevelContents
{
    /// <summary>The models the load measures, each read once.</summary>
    // new: the model cache of the load: LoadPropObject_ and LoadMonsterModel_ keep theirs in gPropModel and gModelPtr
    private sealed class ModelCache(IGameFiles files, TurningModels turning)
    {
        private readonly Dictionary<string, Model?> _models = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<int, BodyModel> _bodies = [];
        public TurningModels Turning { get; } = turning;

        private Model? Of(string name)
        {
            if (!_models.TryGetValue(name, out var model))
            {
                model = files.Exists(name) ? ModelReader.Parse(files.Read(name)) : null;
                _models[name] = model;
            }
            return model;
        }

        private readonly Dictionary<string, ModelAnimations> _propAnimations = new(StringComparer.OrdinalIgnoreCase);

        public ModelAnimations PropAnimations(string name)
        {
            if (!_propAnimations.TryGetValue(name, out var sets))
            {
                sets = new ModelAnimations(FightData.Sequences(Of(name)));
                sets.Read([], filtered: false);
                _propAnimations.Add(name, sets);
            }
            return sets;
        }

        public int Groups(string name) => Of(name)?.Parts.LastOrDefault()?.GroupCount ?? 0;

        public float Height(string name) => Of(name)?.Height(0) ?? 0f;

        /// <summary>
        /// The body model of a creature's template: its animation sets and attach points, loaded once per model kind, for the first
        /// creature that asks (the level's in slot order, then each one made), as <c>gModelPtr</c> keeps them until the segment is unloaded.
        /// </summary>
        // orig: LoadMonsterGFX_ (monster.c); as the original behaves: the model loaded when gModelPtr[kind] is empty (DoneMonsters_ (monster.c) empties
        // kinds 0 to 127 as the segment unloads); C# (BodyModel.Load)
        // C: the kind is MyMONModel_'s, the template's +0xB0 (or 119 for a creature in form 3, which the walk does not make)
        public BodyModel Body(string name, int mon, MonsterRecord template)
        {
            if (!_bodies.TryGetValue(template.Model, out var body))
            {
                body = BodyModel.Load(Of(name), mon, template.Model, BodyModel.Template(template));
                _bodies[template.Model] = body;
            }
            return body;
        }

        private readonly Dictionary<int, IReadOnlyList<int>?> _monsterTextures = [];

        // orig: LoadMonMDLExtend_ (monant.c), Model_AddAnimTex_ (model.c); attachments append to part zero
        public IReadOnlyList<int>? MonsterTextures(string name, int kind, GameExeTables tables)
        {
            if (_monsterTextures.TryGetValue(kind, out var cached))
            {
                return cached;
            }
            List<int>? frames = null;
            var extensions = tables.Models.Extensions;
            for (int i = tables.Models.Monsters[kind].Model.FirstExtension; i != 0; i = extensions[i].Next)
            {
                var entry = extensions[i];
                if (entry.Kind != ModelExtensionKind.AnimatedTexture)
                {
                    continue;
                }
                frames ??= [];
                if (Of(name)?.Parts.FirstOrDefault() is { } part && (uint)entry.Value < part.Textures.Count)
                {
                    var path = TextureFolder + entry.FileName;
                    frames.Add(AnimatedTextureHeader.FrameCount(files.Read(path)) ?? throw new ContentFormatException($"Invalid animated texture: {path}"));
                }
            }
            return _monsterTextures[kind] = frames;
        }

        public float Lift(string name) => Height(name) * HalfHeight;

        /// <summary>The model's polygon group count, for the eyes.</summary>
        public byte EyeParts(string name) => ModelEyes.Parts(Of(name));
    }
}
