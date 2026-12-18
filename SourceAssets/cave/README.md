# Cave source model

`cave.blend` is the original Blender 5.2 source. Unity uses
`Assets/Assets/cave/cave.fbx`, so Blender is not required to open the game.

To update the model, export it as `cave.fbx` using the Unity editor's
`Data/Tools/Unity-BlenderToFBX.py` export settings. Keep object/mesh names and
`cave.fbx.meta` unchanged so scene and collider references remain valid.
The model material `RockBase` is remapped to the URP material `RockBase.mat`.

The scene's `Cave Dressing` prefab supplies the visible rock layers and their
colliders. Its `Crossroads Vault` floor is level at world Y = -0.678 m.
The exported FBX has two lowered vertices on the north lip of the market
(indices 7 and 23 in the current export). When exporting the original Blender
source again, keep these two points near world Y = -0.70 m so the underlying
floor stays below the flat walking surface. Leave the southeast exit on
`RockBase`.
