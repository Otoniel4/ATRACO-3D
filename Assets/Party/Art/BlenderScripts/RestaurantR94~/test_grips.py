"""Ensaya los brazos del elenco con los productos de la carta y el código de alcance."""
from pathlib import Path


ART = Path(__file__).resolve().parents[1]
reach_setup = ART / "HideoutB1Fix~" / "DoorReview36~" / "test_reach.py"
exec(compile(reach_setup.read_text(encoding="utf-8-sig").split("dotnet=")[0], str(reach_setup), "exec"),
     {"__file__": str(reach_setup)})

harness = ART / "ShopObjectsR44~" / "validate_integration.py"
scope = {"__file__": str(harness)}
exec(compile(harness.read_text(encoding="utf-8-sig").split("evidence=compile_test")[0], str(harness), "exec"),
     scope)
ai, out = scope["AI"], scope["OUT"]
test = (harness.parent / "GripTests.cs").read_text(encoding="utf-8-sig")
test = test.replace("ShopObjects/catalog.json", "ShopObjects/restaurant_menus.json")
test = test.replace('counter.GetProperty("width").GetSingle()*.5f+.255f+(cashier?depositOffset:-depositOffset)',
                    'counter.GetProperty("width").GetSingle()*.5f+.16f+(cashier?.06f:-.06f)')
test = test.replace("support.Touches(center+q*leftPoint)", "support.Touches(center+q*leftPoint,.016f)")
test = test.replace("error<.025f", "error<(two?.016f:.025f)")
(out / "RestaurantRig94.cs").write_text(test, encoding="utf-8")
(out / "Attributes.cs").write_text(
    "namespace UnityEngine { public class ScriptableObject {} "
    "public class CreateAssetMenuAttribute : System.Attribute { public string menuName; } }",
    encoding="utf-8",
)
sources = [out / name for name in ("Math.cs", "Stubs.cs", "DepositFixture.cs", "Attributes.cs", "RestaurantRig94.cs")]
sources.extend(ai / (name + ".cs") for name in (
    "PedestrianReach", "CommerceSupportHand", "SurfaceHandPose", "CommerceFingerPose", "CashGripGeometry", "HandPose",
))
scope["compile_test"]("RestaurantRig94", sources, "GripTests44")
