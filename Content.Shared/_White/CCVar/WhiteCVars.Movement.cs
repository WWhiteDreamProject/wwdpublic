using Robust.Shared.Configuration;

namespace Content.Shared._White.CCVar;

public sealed partial class WhiteCVars
{
    public static readonly CVarDef<bool> DefaultSprinting =
        CVarDef.Create("movement.default_sprint", true, CVar.CLIENT | CVar.REPLICATED | CVar.ARCHIVE);
}
