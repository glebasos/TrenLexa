using Godot;

public enum WeaponType { Pistol, Rifle, Shotgun, SMG, Sniper }
public enum FireMode { Semi, Auto, Burst }

[GlobalClass]
public partial class WeaponData : Resource
{
	[ExportGroup("General")]
	[Export] public string WeaponName = "Weapon";
	[Export] public WeaponType Type = WeaponType.Rifle;
	[Export] public PackedScene WeaponScene;
	[Export] public Vector3 ViewmodelPosition = Vector3.Zero;
	[Export] public Vector3 ViewmodelRotation = Vector3.Zero; // degrees

	[ExportGroup("Firing")]
	[Export] public FireMode Mode = FireMode.Auto;
	[Export] public int BurstCount = 3;
	[Export] public float Damage = 25.0f;
	[Export] public float FireRate = 600.0f; // rounds per minute
	[Export] public float Range = 200.0f;
	[Export] public int PelletsPerShot = 1; // >1 for shotguns

	[ExportGroup("Ammo")]
	[Export] public int MagazineSize = 30;
	[Export] public int MaxReserveAmmo = 120;
	[Export] public float ReloadTime = 2.0f;

	[ExportGroup("Spread")]
	[Export] public float HipSpread = 2.0f; // degrees
	[Export] public float AdsSpread = 0.3f; // degrees
	[Export] public float MoveSpreadMultiplier = 1.5f;

	[ExportGroup("Recoil")]
	[Export] public float RecoilVertical = 0.3f; // degrees per shot
	[Export] public float RecoilHorizontal = 0.1f; // degrees per shot (random ±)
	[Export] public float RecoilRecovery = 5.0f; // degrees per second

	[ExportGroup("ADS")]
	[Export] public float AdsZoom = 1.5f;
	[Export] public Vector3 AdsPosition = Vector3.Zero;  // where the weapon sits when fully aimed
	[Export] public Vector3 AdsRotation = Vector3.Zero;  // weapon rotation when fully aimed
	[Export] public float AdsSpeed = 8.0f;
	[Export] public float AdsSpeedMultiplier = 0.6f;
}
