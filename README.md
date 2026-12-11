# DatacenterXR

DatacenterXR is the Unity Quest client for AR-IMMS Flow 5. It combines QR rack identification, a mixed-reality rack model, native node panels, Grafana viewing, and technician maintenance workflows.

## Open the project

1. Install Unity `6000.6.0f1` through Unity Hub. For Quest builds, include **Android Build Support**, **Android SDK & NDK Tools**, and **OpenJDK**. [Unity Android setup](https://docs.unity.com/en-us/engine/6000.0/manual/platform-specific/android/getting-started/sdksetup)
2. Add this repository folder to Unity Hub. Let Unity restore packages using `Packages/manifest.json` and `Packages/packages-lock.json` and complete the initial import.
3. Open `Assets/Scenes/MRLab.unity`. For a Quest build, use the Meta Quest or Android build profile with `MRLab` enabled.
4. Configure the team test Core URL, rack QR, and verified asset mappings locally. The team supplies authenticated test access and any Grafana or incident investigation routes separately. [Flow 5 test setup](Docs/Flow5_Local_Web_Quest_Test.md)

Keep assets and their `.meta` files together when moving or renaming them. Use the Unity Project window for asset moves. The scene and prefab references depend on those GUIDs. [Unity asset workflow](https://docs.unity3d.com/Manual/AssetWorkflow.html)

The disposable USB test kit, APKs, imported Unity cache, and workstation-specific settings live outside the shared source. Test accounts, signing keys, and deployment configuration belong in the team's local environment.

## Project documentation

- [Publish to the team GitHub organization](Docs/GitHub_Publishing_Guide.md)
- [Flow 5 local web and Quest test](Docs/Flow5_Local_Web_Quest_Test.md)
- [Rack asset inventory and provenance](Docs/RackAssetInventory.md)
- [Native dashboard visual contract](Docs/ServerDashboardDesign.md)
