using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HarmonyLib;
using Nautilus.Handlers;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UWE;
using static ErrorMessage;

namespace Tweaks_Fixes
{
    public static class Util
    {
        static Dictionary<TechType, float> itemMassDic = new Dictionary<TechType, float>();

        public static bool GetTarget(Vector3 startPos, Vector3 dir, float distance, out RaycastHit hitInfo)
        {
            //return Physics.Raycast(startPos, dir, out hitInfo, distance, Voxeland.GetTerrainLayerMask(), QueryTriggerInteraction.Ignore);
            return Physics.Raycast(startPos, dir, out hitInfo, distance);
        }

        public static Vector3Int Vecto3ToVecto3int(Vector3 pos)
        {
            int x = Mathf.RoundToInt(pos.x);
            int y = Mathf.RoundToInt(pos.y);
            int z = Mathf.RoundToInt(pos.z);
            return new Vector3Int(x, y, z);
        }

        public static bool IsLightOn(Vehicle vehicle)
        {
            Light[] lights = vehicle.GetComponentsInChildren<Light>();
            foreach (Light l in lights)
            {
                if (l.enabled && l.gameObject.activeInHierarchy && l.intensity > 0f && l.range > 0f)
                    return true;
            }
            return false;
        }

        public static bool CanVehicleBeAttacked(Vehicle vehicle)
        {
            if (GameModeUtils.IsInvisible() || ConfigMenu.aggrMult.Value == 0)
                return false;

            bool playerInside = Player.main.currentMountedVehicle == vehicle;
            if (playerInside)
            {
                return Player.main.CanBeAttacked();
            }
            else if (ConfigMenu.emptyVehiclesCanBeAttacked.Value == ConfigMenu.EmptyVehiclesCanBeAttacked.No)
            {
                return false;
            }
            else if (ConfigMenu.emptyVehiclesCanBeAttacked.Value == ConfigMenu.EmptyVehiclesCanBeAttacked.TF_default_setting || ConfigMenu.emptyVehiclesCanBeAttacked.Value == ConfigMenu.EmptyVehiclesCanBeAttacked.Yes)
            {
                return true;
            }
            else if (ConfigMenu.emptyVehiclesCanBeAttacked.Value == ConfigMenu.EmptyVehiclesCanBeAttacked.TF_empty_vehicle_can_be_attacked_setting_light)
            {
                return IsLightOn(vehicle);
            }
            return true;
        }

        public static IEnumerator Cook(GameObject go)
        {
            TechType cookedTT = TechData.GetProcessed(CraftData.GetTechType(go.gameObject));
            //Main.logger.LogDebug("CookFish " + go.name + " cookedData " + cookedData);
            if (cookedTT == TechType.None)
                yield break;

            TaskResult<GameObject> result = new TaskResult<GameObject>();
            yield return CraftData.InstantiateFromPrefabAsync(cookedTT, (IOut<GameObject>)result);
            GameObject cooked = result.Get();
            cooked.transform.position = go.transform.position;
            cooked.transform.rotation = go.transform.rotation;
            Rigidbody cookedRB = cooked.GetComponent<Rigidbody>();
            Rigidbody rb_ = go.GetComponent<Rigidbody>();
            cookedRB.mass = rb_.mass;
            cookedRB.velocity = rb_.velocity;
            cookedRB.angularDrag = 1;
            cookedRB.drag = 1; // WorldForces.Start overwrites drag 
            DestroyEntity(go);
        }

        public static Component CopyComponent(Component original, GameObject destination)
        {
            System.Type type = original.GetType();
            Component copy = destination.AddComponent(type);
            // Copied fields can be restricted with BindingFlags
            System.Reflection.FieldInfo[] fields = type.GetFields();
            foreach (System.Reflection.FieldInfo field in fields)
            {
                field.SetValue(copy, field.GetValue(original));
            }
            return copy;
        }

        public static T CopyComponent<T>(T original, GameObject destination) where T : Component
        {
            Type type = ((object)original).GetType();
            Component component = destination.AddComponent(type);
            foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public))
                field.SetValue((object)component, field.GetValue((object)original));
            return component as T;
        }

        public static void DropItems(ItemsContainer container)
        {
            List<Pickupable> pickList = new List<Pickupable>();
            foreach (var pair in container._items)
            {
                List<InventoryItem> items = pair.Value.items;
                for (int index = 0; index < items.Count; ++index)
                    pickList.Add(items[index].item);
            }
            foreach (Pickupable p in pickList)
            {
                //AddDebug("Drop  " + p.GetTechName());
                p.Drop();
            }
        }

        public static bool IsEquipped(TechType tt)
        {
            if (tt == TechType.None)
                return false;

            foreach (var kv in Inventory.main.equipment.equipment)
            {
                if (kv.Value == null)
                    continue;

                if (kv.Value._techType == tt)
                    return true;
            }
            return false;
        }

        public static bool IsOneHanded(PlayerTool playerTool)
        {
            if (playerTool is DiveReel)
                return true;

            if (playerTool is StasisRifle)
                return false;

            if (playerTool is PlaceTool)
                return true;

            if (playerTool is FireExtinguisher)
                return true;

            if (playerTool.TryGetComponent<Creature>(out _))
                return true;

            return playerTool.hasBashAnimation;
        }

        public static bool IsDecoPlant(GameObject go)
        {
            if (go.TryGetComponent<Creature>(out _))
                return false;

            if (go.TryGetComponent<Pickupable>(out _))
                return false;

            if (go.TryGetComponent<SpawnOnKill>(out _))
                return false;

            if (go.TryGetComponent<FruitPlant>(out _))
                return false;

            if (go.TryGetComponent<Rigidbody>(out _) == false)
                return false;

            if (go.TryGetComponent<LiveMixin>(out _) == false)
                return false;

            if (go.TryGetComponent<Vehicle>(out _))
                return false;

            if (go.TryGetComponent<EnergyMixin>(out _))
                return false;

            if (go.TryGetComponent<PowerRelay>(out _))
                return false;

            switch (GetObjectSurfaceType(go))
            {
                case VFXSurfaceTypes.none:
                case VFXSurfaceTypes.vegetation:
                case VFXSurfaceTypes.fallback:
                case VFXSurfaceTypes.coral:
                    return true;
                default:
                    return false;
            }
        }

        public static void FreezeObject(GameObject go, bool state)
        {
            WorldForces wf = go.GetComponent<WorldForces>();
            Rigidbody rb = go.GetComponent<Rigidbody>();
            if (wf && rb)
            {
                wf.enabled = !state;
                rb.isKinematic = state;
            }
        }

        public static Bounds GetAABB(GameObject go)
        {
            FixedBounds fb = go.GetComponent<FixedBounds>();
            Bounds bounds = fb == null ? UWE.Utils.GetEncapsulatedAABB(go) : fb.bounds;
            return bounds;
        }

        public static string GetGameObjectPath(GameObject obj)
        {
            string path = "/" + obj.name;
            while (obj.transform.parent != null)
            {
                obj = obj.transform.parent.gameObject;
                path = "/" + obj.name + path;
            }
            return path;
        }

        public static bool IsDead(GameObject go)
        {
            LiveMixin liveMixin = go.GetComponent<LiveMixin>();
            return liveMixin && !liveMixin.IsAlive();
        }

        public static bool IsDestroyed(GameObject gameObject)
        {
            // UnityEngine overloads the == opeator for the GameObject type
            // and returns null when the object has been destroyed, but 
            // actually the object is still there but has not been cleaned up yet
            // if we test both we can determine if the object has been destroyed.
            return gameObject == null && !ReferenceEquals(gameObject, null);
        }

        public static bool IsDestroyed(Component component)
        {
            return component == null && !ReferenceEquals(component, null);
        }

        public static bool IsRawFish(GameObject go)
        {
            return go.TryGetComponent<Creature>(out _) && go.TryGetComponent<Eatable>(out _);
        }

        public static bool IsCreatureAlive(GameObject go)
        {
            if (go.TryGetComponent<Creature>(out _) == false)
                return false;

            if (go.TryGetComponent(out LiveMixin liveMixin) == false)
                return false;

            return liveMixin.IsAlive();
        }

        public static void MakeEatable(GameObject go, float food)
        {
            Eatable eatable = go.EnsureComponent<Eatable>();
            eatable.foodValue = food;
            eatable.despawns = IsRawFish(go);
        }

        public static void MakeDrinkable(GameObject go, float water)
        {
            Eatable eatable = go.EnsureComponent<Eatable>();
            eatable.waterValue = water;
            eatable.despawns = IsRawFish(go);
        }

        public static void MakeEatable(GameObject go, EatableData data)
        {
            Eatable eatable = go.EnsureComponent<Eatable>();
            eatable.waterValue = data.water;
            eatable.foodValue = data.food;
            eatable.despawns = IsRawFish(go);
        }

        public static void Message(string str)
        {
            int count = main.messages.Count;
            if (count == 0)
                AddDebug(str);
            else
            {
                _Message message = main.messages[main.messages.Count - 1];
                message.messageText = str;
                message.entry.text = str;
            }
        }

        public static float NormalizeTo01range(int value, int min, int max)
        {
            float fl;
            int oldRange = max - min;

            if (oldRange == 0)
                fl = 0f;
            else
                fl = ((float)value - (float)min) / (float)oldRange;

            return Mathf.Clamp01(fl);
        }

        public static float NormalizeTo01range(float value, float min, float max)
        {
            float fl;
            float oldRange = max - min;

            if (oldRange == 0)
                fl = 0f;
            else
                fl = ((float)value - (float)min) / (float)oldRange;

            return Mathf.Clamp01(fl);
        }

        public static int NormalizeToRange(int value, int oldMin, int oldMax, int newMin, int newMax)
        {
            int oldRange = oldMax - oldMin;
            int newValue;

            if (oldRange == 0)
                newValue = newMin;
            else
            {
                int newRange = newMax - newMin;
                newValue = ((value - oldMin) * newRange) / oldRange + newMin;
            }
            return newValue;
        }

        public static float NormalizeToRange(float value, float oldMin, float oldMax, float newMin, float newMax)
        {
            float oldRange = oldMax - oldMin;
            float newValue;

            if (oldRange == 0)
                newValue = newMin;
            else
            {
                float newRange = newMax - newMin;
                newValue = ((value - oldMin) * newRange) / oldRange + newMin;
            }
            return newValue;
        }

        static IEnumerator PlayClip(Animator animator, string name, float delay = 0f)
        {
            AddDebug("PlayClip start " + delay);
            yield return new WaitForSeconds(delay);
            AddDebug("PlayClip " + name);
            animator.Play(name);
        }

        static bool CloseToPosition(Vector3 pos1, Vector3 pos2, float range) => (pos1 - pos2).sqrMagnitude < range * range;

        public static void FindObjectClosestToPlayer(float dist)
        {
            Transform[] ts = UnityEngine.Object.FindObjectsOfType<Transform>();
            AddDebug("Transforms found " + ts.Length);
            List<GameObject> list = new List<GameObject>();
            foreach (Transform t in ts)
            {
                if (t.GetComponentInParent<Player>())
                    continue;

                Vector3 dir = t.transform.position - Player.mainObject.transform.position;
                if (dir.magnitude < dist)
                    list.Add(t.gameObject);
            }
            foreach (GameObject go in list)
            {
                AddDebug(" " + go.name);
                Main.logger.LogInfo("FindObjectClosestToPlayer " + go.name);
            }
        }

        public static void EnsureFruits(GameObject go)
        {
            PickPrefab[] pickPrefabs = go.GetComponentsInChildren<PickPrefab>(true);
            if (pickPrefabs.Length == 0)
                return;

            FruitPlant fp = go.EnsureComponent<FruitPlant>();
            fp.fruitSpawnEnabled = true;
            //AddDebug(__instance.name + " fruitSpawnInterval orig " + fp.fruitSpawnInterval);
            fp.fruitSpawnInterval = ConfigToEdit.fruitGrowTime.Value * DayNightCycle.kDayLengthSeconds;
            if (fp.fruitSpawnInterval == 0f)
                fp.fruitSpawnInterval = 1f;
            //AddDebug(__instance.name + " fruitSpawnInterval after " + fp.fruitSpawnInterval);
            fp.fruits = pickPrefabs;
        }

        public static VFXSurfaceTypes GetObjectSurfaceType(GameObject obj)
        {
            VFXSurfaceTypes result = VFXSurfaceTypes.none;
            if (obj)
            {
                VFXSurface vfxSurface = obj.GetComponent<VFXSurface>();
                if (vfxSurface)
                {
                    return vfxSurface.surfaceType;
                }
                vfxSurface = obj.FindAncestor<VFXSurface>();
                if (vfxSurface == null)
                    vfxSurface = obj.GetComponentInChildren<VFXSurface>();

                if (vfxSurface)
                    result = vfxSurface.surfaceType;
            }
            return result;
        }

        static IEnumerator PrintMass(TechType techType)
        {
            CoroutineTask<GameObject> request = CraftData.GetPrefabForTechTypeAsync(techType, false);
            yield return request;
            GameObject go = request.GetResult();
            if (go)
            {
                Rigidbody rb = go.GetComponent<Rigidbody>();
                if (rb)
                {
                    string name = Language.main.Get(techType);
                    string s = techType + ", " + name + ", mass " + rb.mass;
                    //massList.Add(s);
                }
            }
        }

        public static GameObject GetEntityRoot(GameObject go)
        {
            UniqueIdentifier ui = go.GetComponentInParent<UniqueIdentifier>();
            return ui != null ? ui.gameObject : null;
        }

        public static IEnumerable<GameObject> FindAllRootGameObjects()
        {
            return Resources.FindObjectsOfTypeAll<Transform>()
                .Where(t => t.parent == null)
                .Select(x => x.gameObject);
        }

        public static void AddVFXsurfaceComponent(this GameObject go, VFXSurfaceTypes type)
        {
            VFXSurface vFXSurface = go.GetComponentInChildren<VFXSurface>();
            if (vFXSurface == null)
                vFXSurface = go.AddComponent<VFXSurface>();

            vFXSurface.surfaceType = type;
        }

        public static IEnumerator SpawnAsync(TechType techType, Vector3 pos = default, bool fadeIn = false)
        {
            //AddDebug("SpawnAsync " + techType + " " + pos);
            GameObject prefab;
            TaskResult<GameObject> result = new TaskResult<GameObject>();
            yield return CraftData.GetPrefabForTechTypeAsync(techType, false, result);
            prefab = result.Get();
            LargeWorldEntity_.spawningNearPlayer = true;
            GameObject go = prefab == null ? Utils.CreateGenericLoot(techType) : Utils.SpawnFromPrefab(prefab, null);
            if (go != null)
            {
                if (pos == default)
                {
                    Transform camTr = MainCamera.camera.transform;
                    go.transform.position = camTr.position + camTr.forward * 3f;
                }
                else
                    go.transform.position = pos;
                //AddDebug("Spawn " + techType + " " + pos);
                //AttachPing(go);
                CrafterLogic.NotifyCraftEnd(go, techType);
            }
            LargeWorldEntity_.spawningNearPlayer = false;
        }

        public static void SaveInventoryItemMass()
        {
            if (Inventory.main == null || Inventory.main._container == null)
                return;

            foreach (InventoryItem inventoryItem in Inventory.main._container)
            {
                Rigidbody rb = inventoryItem.item.GetComponent<Rigidbody>();
                itemMassDic[inventoryItem._techType] = rb.mass;
            }
        }

        public static float GetItemMass(InventoryItem inventoryItem)
        {
            if (itemMassDic.TryGetValue(inventoryItem._techType, out float mass))
                return mass;

            Rigidbody rb = inventoryItem.item.GetComponent<Rigidbody>();
            itemMassDic[inventoryItem._techType] = rb.mass;
            return rb.mass;
        }

        public static float GetItemMass(TechType techType)
        {
            if (itemMassDic.TryGetValue(techType, out float mass))
                return mass;

            return 0;
        }

        public static IEnumerator AddToContainerAsync(TechType techType, ItemsContainer container, bool pickupSound)
        {
            TaskResult<GameObject> prefabResult = new TaskResult<GameObject>();
            yield return CraftData.InstantiateFromPrefabAsync(techType, prefabResult);
            GameObject gameObject = prefabResult.Get();
            if (gameObject == null)
                yield break;

            Pickupable pickupable = gameObject.GetComponent<Pickupable>();
            if (!pickupable)
            {
                UnityEngine.Object.Destroy(gameObject);
                yield break;
            }
            if (!container.HasRoomFor(pickupable))
            {
                UnityEngine.Object.Destroy(gameObject);
                yield break;
            }
            pickupable.Initialize();
            if (pickupSound)
                pickupable.PlayPickupSound();

            InventoryItem item = new InventoryItem(pickupable);
            container.UnsafeAdd(item);
        }

        public static float CelciusToFahrenhiet(float celcius)
        {
            return celcius * 1.8f + 32f;
        }

        public static bool IsGraphicsPresetHighDetail()
        {
            return GraphicsPreset.GetPresets()[QualitySettings.GetQualityLevel()].detail == 2;
        }

        public static bool IsGraphicsPresetDetailMediumOrHigh()
        {
            return GraphicsPreset.GetPresets()[QualitySettings.GetQualityLevel()].detail > 0;
        }

        public static string GetRawBiomeName()
        {
            AtmosphereDirector atmosphereDirector = AtmosphereDirector.main;
            if (atmosphereDirector)
            {
                string biomeOverride = atmosphereDirector.GetBiomeOverride();
                if (!string.IsNullOrEmpty(biomeOverride))
                    return biomeOverride;
            }
            LargeWorld largeWorld = LargeWorld.main;
            return largeWorld && Player.main ? largeWorld.GetBiome(Player.main.transform.position) : "<unknown>";
        }

        public static string UppercaseFirstCharacter(string s)
        {
            return s[0].ToString().ToUpper() + s.Substring(1);
        }

        public static GameObject FindChild(this GameObject parent, string name)
        {
            for (int index = 0; index < parent.transform.childCount; ++index)
            {
                Transform child = parent.transform.GetChild(index);
                if (child.name == name)
                    return child.gameObject;
            }
            return null;
        }

        public static void AttachPing(GameObject go, PingType pingType = PingType.Signal, string name = null, Transform origin = null)
        {
            PingInstance pi = go.EnsureComponent<PingInstance>();
            pi.pingType = pingType;
            pi.origin = origin == null ? go.transform : origin;
            if (name.IsNullOrWhiteSpace())
                name = go.name;

            pi.SetLabel(Language.main.Get(name));
        }

        public static bool IsFishCooked(EcoTarget ecoTarget)
        {
            if (ecoTarget == null || ecoTarget.type != EcoTargetType.DeadMeat)
                return false;

            return ecoTarget.TryGetComponent<Creature>(out _) == false;
        }

        public static bool IsPickupableInContainer(Pickupable pickupable)
        {
            return pickupable.inventoryItem != null;
        }

        public static bool IsPickupableInContainer(Component component)
        {
            Pickupable p = component.GetComponent<Pickupable>();
            return p != null && p.inventoryItem != null;
        }

        public static bool IsPickupableInContainer(GameObject go)
        {
            Pickupable p = go.GetComponent<Pickupable>();
            return p != null && p.inventoryItem != null;
        }

        public static bool IsAnimationPlaying(Animator animator, int layerIndex = 0)
        {
            if (animator == null || !animator.enabled || !animator.gameObject.activeInHierarchy)
                return false;

            AnimatorStateInfo stateInfo = animator.GetCurrentAnimatorStateInfo(layerIndex);
            return stateInfo.length > 0 && stateInfo.normalizedTime < 1.0f;
        }

        public static string TruncateAfterFirstCharacter(string input, char c)
        {
            if (string.IsNullOrEmpty(input))
                return input;

            int index = input.IndexOf(c);
            if (index >= 0)
                return input.Substring(0, index);

            return input;
        }

        public static Transform GetExosuitLightsTransform(Exosuit exosuit)
        {
            //Main.logger.LogDebug("GetLightsTransform");
            Transform t = exosuit.leftArmAttach.Find("lights_parent");
            if (t == null)
                t = exosuit.transform.Find("lights_parent");

            if (t == null)
                Main.logger.LogError("GetExosuitLightsTransform could not get light transform");

            return t;
        }

        public static bool IsFacingCamera(GameObject go)
        {
            if (Camera.main == null)
                return false;
            // Direction from object to camera
            Vector3 toCamera = Camera.main.transform.position - go.transform.position;
            // Normalize vectors for accurate dot product
            Vector3 objectForward = go.transform.forward;
            // Dot product: 1 = exactly facing, 0 = perpendicular, -1 = facing away
            float dotProduct = Vector3.Dot(objectForward.normalized, toCamera.normalized);
            return dotProduct > 0;
        }

        public static IEnumerator Rotate(Transform transform, float duration, Vector3 rotation)
        {
            float elapsedTime = 0f;
            Vector3 initialRotation = transform.localEulerAngles;
            //AddDebug("Rotate " + rotation);
            while (elapsedTime < duration)
            {
                elapsedTime += Time.deltaTime;
                //float progress = Mathf.Clamp01(elapsedTime / duration);
                //Vector3 rot = Vector3.Lerp(initialRotation, rotation, progress);
                Vector3 rot = rotation * Time.deltaTime / duration;
                transform.Rotate(rot, Space.Self);
                //transform.localEulerAngles = Vector3.Lerp(initialRotation, rotation, progress);
                yield return null;
            }
            transform.localEulerAngles = initialRotation + rotation;
            //AddDebug("stop Rotate " + transform.localEulerAngles);
        }

        public static IEnumerator PlayFMODAsset(FMODAsset asset, Vector3 position, float delay = 0)
        {
            //AddDebug("PlayFMODAsset " + delay);
            yield return new WaitForSeconds(delay);
            FMODUWE.PlayOneShot(asset, position);
        }

        public static IEnumerator DelayMethodCall(Action action, float delaySeconds)
        {
            yield return new WaitForSeconds(delaySeconds);
            action?.Invoke();
        }

        public static IEnumerator DelayMethodCall(Action action, int framesToWait)
        {
            while (framesToWait > 0)
            {
                framesToWait--;
                yield return null;
            }
            action?.Invoke();
        }

        public static int GetNumModules(Vehicle vehicle, TechType moduleTT)
        {
            int count = 0;
            for (int i = 0; i < vehicle.slotIDs.Length; ++i)
            {
                TechType tt = vehicle.modules.GetTechTypeInSlot(vehicle.slotIDs[i]);
                if (tt == moduleTT)
                    count++;
            }
            return count;
        }

        public static bool HasModule(Vehicle vehicle, TechType moduleTT)
        {
            for (int i = 0; i < vehicle.slotIDs.Length; ++i)
            {
                TechType tt = vehicle.modules.GetTechTypeInSlot(vehicle.slotIDs[i]);
                if (tt == moduleTT)
                    return true;
            }
            return false;
        }

        static public float GetFishFoodValue(float food)
        {
            if (ConfigMenu.eatRawFish.Value == ConfigMenu.EatingRawFish.TF_default_setting || food <= 0)
                return food;

            float min = 0, max = 0;
            if (ConfigMenu.eatRawFish.Value == ConfigMenu.EatingRawFish.TF_eat_raw_fish_setting_harmless)
            {
                min = 0;
                max = food;
            }
            else if (ConfigMenu.eatRawFish.Value == ConfigMenu.EatingRawFish.TF_eat_raw_fish_setting_risky)
            {
                min = -food;
                max = food;
            }
            else if (ConfigMenu.eatRawFish.Value == ConfigMenu.EatingRawFish.TF_eat_raw_fish_setting_harmful)
            {
                min = -food;
                max = 0;
            }
            return UnityEngine.Random.Range(min, max);
        }

        public static void DestroyEntity(GameObject go)
        {
            LargeWorldEntity lwe = go.GetComponentInChildren<LargeWorldEntity>();
            if (lwe)
                lwe.enabled = false;

            UnityEngine.Object.Destroy(go);
        }

        public static bool IsCloseToPosition(Vector3 position, Vector3 target, float range)
        {
            return (position - target).sqrMagnitude < range * range;
        }

        public static bool CanPlayerEat()
        {
            if (GameModeUtils.IsOptionActive(GameModeOption.NoSurvival))
                return false;

            bool cantEat = ConfigMenu.cantEatUnderwater.Value && Player.main.isUnderwater.value;
            return !cantEat;
        }

        public static bool CanPlayerEat(GameObject go)
        {
            if (go.TryGetComponent<Eatable>(out _) == false)
                return false;

            if (ConfigToEdit.vegan.Value)
            {
                if (go.TryGetComponent<Creature>(out _))
                    return false;

                EcoTarget[] ets = go.GetComponents<EcoTarget>();
                foreach (EcoTarget et in ets)
                {
                    if (et.type == EcoTargetType.DeadMeat) // cooked fish
                        return false;
                }
            }
            return CanPlayerEat();
        }

        public static void MakeUnmovable(this GameObject go)
        {
            //Main.logger.LogMessage("MakeUnmovable " + go.name);
            //AddDebug($"MakeUnmovable {go.name}");
            Rigidbody rb = go.GetComponent<Rigidbody>();
            if (rb)
                UnityEngine.Object.Destroy(rb);

            WorldForces wf = go.GetComponent<WorldForces>();
            if (wf)
                UnityEngine.Object.Destroy(wf);

            ImmuneToPropulsioncannon itpc = go.GetComponent<ImmuneToPropulsioncannon>();
            if (itpc)
                UnityEngine.Object.Destroy(itpc);
        }

        public static List<GameObject> FindObjectsInRadius(Vector3 center, float radius, GameObject[] exclusions = null)
        {
            GameObject[] allObjects = GameObject.FindObjectsOfType<GameObject>();
            List<GameObject> objectsInRange = new List<GameObject>();
            //HashSet<GameObject> exclusions_ = new HashSet<GameObject>(exclusions);
            foreach (GameObject obj in allObjects)
            {
                //if (exclusions != null && exclusions_.Contains(obj))
                //    continue;

                //if (targetTags != null && targetTags.Length > 0)
                //{
                //    bool hasValidTag = false;
                //    foreach (string tag in targetTags)
                //    {
                //        if (obj.CompareTag(tag))
                //        {
                //            hasValidTag = true;
                //            break;
                //        }
                //    }
                //    if (!hasValidTag) continue;
                //}
                float distance = Vector3.Distance(center, obj.transform.position);
                if (distance <= radius)
                    objectsInRange.Add(obj);
            }
            return objectsInRange;
        }

        public static IItemsContainer GetOpenContainer()
        {
            IItemsContainer itemsContainer = null;
            for (int i = 0; i < Inventory.main.usedStorage.Count; i++)
            {
                itemsContainer = Inventory.main.GetUsedStorage(i);
                if (itemsContainer != null)
                    break;
            }
            return itemsContainer;
        }

        public static List<Transform> FindAllChildren(this Transform parent, string name, bool recursive = false)
        {
            List<Transform> results = new List<Transform>();
            //Main.logger.LogDebug($"{parent.name} FindAllChildren childCount {parent.childCount}");
            foreach (Transform child in parent)
            {
                //Main.logger.LogDebug($"{parent.name} child {child.name}");
                if (child.name == name)
                    results.Add(child);

                if (recursive && child.childCount > 0)
                    results.AddRange(child.FindAllChildren(name, true));
            }
            return results;
        }

        public static HashSet<TechType> CreateFragmentTechTypeHashSet()
        {
            var hashSet = new HashSet<TechType>();
            foreach (TechType techType in Enum.GetValues(typeof(TechType)))
            {
                if (techType.ToString().IndexOf("fragment", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    hashSet.Add(techType);
                }
            }
            return hashSet;
        }

        public static bool ContainsIgnoreCase(this string s, string ss)
        {
            return s.IndexOf(ss, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static void DisableShadowCasting(this Transform renderer)
        {
            //Main.logger.LogDebug("DisableShadowCasting " + t.name);
            Renderer r = renderer.GetComponent<Renderer>();
            if (r == null)
            {
                Main.logger.LogError($"DisableShadowCasting {renderer.name} has no renderer");
                return;
            }
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public static void DisableShadowCasting(this Transform root, RendererData data)
        {
            //Main.logger.LogDebug($"DisableShadowCasting {root.name}");
            if (data == null)
            {
                Main.logger.LogError($"DisableShadowCasting {root.name} RendererData  null ");
                return;
            }
            //Main.logger.LogDebug($"DisableShadowCasting root {root.name}  data.parentPath {data.parentPath} ");
            Transform parent = root.Find(data.parentPath);
            if (parent == null)
            {
                Main.logger.LogWarning($"DisableShadowCasting {root.name} {root.childCount} RendererData parent null " + data.parentPath);
                return;
            }
            if (data.renderers == null)
            {
                //Main.logger.LogDebug($"DisableShadowCasting {root.name} renderers null");
                parent.DisableShadowCastingInChildren();
                return;
            }
            foreach (string rendererName in data.renderers)
            {
                //Main.logger.LogDebug($"DisableShadowCasting parent {parent.name} rendererName {rendererName}");
                Transform rendererT = parent.Find(rendererName);
                if (rendererT == null)
                    continue;

                rendererT.DisableShadowCasting();
            }
        }

        public static void EnableShadowCasting(this Transform root, RendererData data)
        {
            //Main.logger.LogDebug($"EnableShadowCasting {root.name}");
            if (data == null)
            {
                Main.logger.LogError($"EnableShadowCasting {root.name} RendererData  null ");
                return;
            }
            Transform parent;
            if (data.parentPath.IsNullOrWhiteSpace())
                parent = root;
            else
                parent = root.Find(data.parentPath);

            if (parent == null)
            {
                Main.logger.LogError($"EnableShadowCasting {root.name} {root.childCount} RendererData parent null " + data.parentPath);
                return;
            }
            if (data.renderers == null)
            {
                //Main.logger.LogDebug($"EnableShadowCasting {root.name} renderers null");
                parent.EnableShadowCasting();
                return;
            }
            foreach (string rendererName in data.renderers)
            {
                //Main.logger.LogDebug($"EnableShadowCasting parent {parent.name} rendererName {rendererName}");
                Transform rendererT = parent.Find(rendererName);
                if (rendererT == null)
                    continue;

                //rendererT.EnableShadowCasting();
                rendererT.EnableShadowCastingInChildren();
            }
        }

        public static void DisableShadowCastingInChildren(this Transform transform)
        {
            //Main.logger.LogDebug("DisableShadowCastingInChildren " + transform.name);
            Renderer[] rs = transform.GetComponentsInChildren<Renderer>();
            foreach (Renderer r in rs)
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public static void EnableShadowCasting(this Transform transform)
        {
            //Main.logger.LogDebug("EnableShadowCasting " + transform.name);
            Renderer r = transform.GetComponent<Renderer>();
            if (r == null)
            {
                Main.logger.LogDebug("EnableShadowCasting no Renderer " + transform.name);
                return;
            }
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }

        public static void EnableShadowCastingInChildren(this Transform transform)
        {
            Renderer[] rs = transform.GetComponentsInChildren<Renderer>();
            foreach (Renderer r in rs)
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
        }

        public static void DisableShadowCasting(this Transform parent, string path)
        {
            //Main.logger.LogDebug($"DisableShadowCasting {parent.name}  {path}");
            if (path == null)
            {
                parent.DisableShadowCastingInChildren();
                return;
            }
            Transform t = parent.Find(path);
            if (t == null)
            {
                Main.logger.LogError($"DisableShadowCasting {parent.name} has no child {path}");
                return;
            }
            Renderer r = t.GetComponent<Renderer>();
            if (r == null)
            {
                Main.logger.LogError($"DisableShadowCasting {parent.name} has no renderer on go {path}");
                //Component[] components = t.GetComponents<Component>();
                //Main.logger.LogError($"DisableShadowCasting {parent.name} components {components.Length}");
                //foreach (Component c in components)
                //    Main.logger.LogError($"DisableShadowCasting {parent.name} {path} Component {c.GetType().Name}");
                return;
            }
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public static void DisableGlowShader(this GameObject gameObject)
        {
            foreach (Renderer mr in gameObject.GetComponentsInChildren<Renderer>())
            {
                foreach (Material m in mr.materials)
                    m.DisableKeyword("MARMO_EMISSION");
            }
        }

        public static void DisableGlowShader(this Transform root)
        {
            foreach (Renderer mr in root.GetComponentsInChildren<Renderer>())
            {
                foreach (Material m in mr.materials)
                    m.DisableKeyword("MARMO_EMISSION");
            }
        }

        public static void DisableGlowShader(this Transform root, RendererData data)
        {
            if (data == null)
            {
                root.DisableGlowShader();
                return;
            }
            Transform parent = root.Find(data.parentPath);
            if (parent == null)
            {
                Main.logger.LogError($"DisableGlowShader {root.name} has no child {data.parentPath}");
                return;
            }
            if (data.renderers == null)
                parent.DisableGlowShader();
            else
            {
                foreach (string path in data.renderers)
                {
                    Transform t = parent.Find(path);
                    t.DisableGlowShader();
                }
            }
        }

        public static IEnumerator ExecuteAfterGameLoaded(Action action)
        { //UWE.CoroutineHost.StartCoroutine(ExecuteAfterDelay(() => SetupPickupable(__instance)));
            yield return Main.waitUntilGameLoaded;
            action?.Invoke();
        }

        public static void IncreaseLODdistane(this GameObject go)
        {
            LODGroup[] lODGroups = go.GetComponentsInChildren<LODGroup>();
            foreach (LODGroup lODGroup in lODGroups)
            {
                //lODGroup.size *= 22;
                LOD[] lods = lODGroup.GetLODs();
                for (int i = 0; i < lods.Length; i++)
                {
                    lods[i].screenRelativeTransitionHeight *= .3f;
                }
                lODGroup.SetLODs(lods);
                lODGroup.RecalculateBounds();
            }
        }

        public static void ForceLOD(this GameObject go, int index = 0)
        {
            //AddDebug("ForceLODs " + go.name);
            //Main.logger.LogDebug("ForceLODs " + go.name);
            LODGroup[] lods = go.GetComponentsInChildren<LODGroup>();

            foreach (LODGroup lod in lods)
                lod.ForceLOD(index);
        }

        public static void DisableLODs(this GameObject go)
        {
            //AddDebug("DisableLODs " + go.name);
            LODGroup[] lods = go.GetComponentsInChildren<LODGroup>();

            foreach (LODGroup lod in lods)
            {
                LOD[] lods_ = lod.GetLODs();
                for (int i = 1; i < lods_.Length; i++)
                {
                    Renderer[] renderers = lods_[i].renderers;
                    foreach (Renderer renderer in renderers)
                        renderer.enabled = false;
                }
                lod.enabled = false;
            }
        }

        public static void SetEntityCellLevel(GameObject go, LargeWorldEntity.CellLevel newLevel)
        {
            LargeWorldEntity entity = go.GetComponent<LargeWorldEntity>();
            if (entity == null)
            {
                Main.logger.LogError("SetEntityCellLevel No LargeWorldEntity for " + go.name);
                return;
            }
            if (newLevel < entity.cellLevel || IsGraphicsPresetHighDetail())
                entity.cellLevel = newLevel;
        }

        public static void DisableCollision(GameObject go)
        {
            BoxCollider bc = go.GetComponentInChildren<BoxCollider>();
            if (bc == null)
            {
                Main.logger.LogError("DisableCollision No BoxCollider for " + go.name);
                return;
            }
            Vector3 sizeMult = default;
            TechType tt = CraftData.GetTechType(go);
            if (tt == TechType.PurpleTentacle)// writhing weed
                sizeMult = new Vector3(1, 1, 3);

            bc.gameObject.layer = LayerID.Useable;
            bc.isTrigger = true;
            if (sizeMult != default)
                bc.size = new Vector3(bc.size.x * sizeMult.x, bc.size.y * sizeMult.y, bc.size.z * sizeMult.z);
        }

        public static void DisableWavingShader(this GameObject go)
        {
            foreach (MeshRenderer mr in go.GetComponentsInChildren<MeshRenderer>())
            {
                foreach (Material m in mr.materials)
                {
                    //AddDebug(m.shader.name + " DisableKeyword UWE_WAVING");
                    m.DisableKeyword("UWE_WAVING");
                }
            }
        }

        public static void AddElement<T>(ref T[] array, T element)
        {
            if (array.Length == 0)
            {
                array = new T[] { element };
                return;
            }
            Array.Resize(ref array, array.Length + 1);
            array[array.Length - 1] = element;
        }

    }
}