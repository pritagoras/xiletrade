using Xiletrade.Library.Models.Application.Configuration.DTO;

namespace Xiletrade.Library.Models.Application.LiveSearch;

/// <summary>Saved live searches changed.</summary>
public sealed record LiveSearchPresetsChangedMessage(LiveSearchPreset[] Presets);
