# Animal Pens

Vintage Story 1.22.8 mod. Development scaffold; gameplay functionality is not yet implemented.

## Requirements
- Placeable Pen Marker (wall/fence or ground stake).
- Enclosed footprint up to 15 × 15, arbitrary shape, no height validation.
- Absolute containment while active; no natural despawning.
- Persist exact animal positions and entity state across chunk unloads and restarts.
- Restore within the pen if the original position is obstructed.
- Preserve legitimate deaths and prevent duplication.
- Support vanilla and modded animals.

## Build
Install the matching Vintage Story server distribution and .NET SDK. Set VINTAGE_STORY to the directory containing VintagestoryAPI.dll, then run `dotnet build -c Release`.
