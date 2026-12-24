using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using NuclearOption.MissionEditorScripts;
using NuclearOption.MissionEditorScripts.Buttons;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace Pala.Sites;

// Keep the eight UnitOptionProviders and their sticky indices intact. The game
// owns the button colours, label, dropdown, side, position and repeat toggle.
[HarmonyPatch(typeof(NewUnitPanel),"GetTabButtons")]
static class SiteTabList {
    static void Postfix(NewUnitPanel __instance,ref Button[] __result){
        if(!__instance.TryGetComponent<SiteMenu>(out var sites) || !sites.Tab)return;
        Array.Resize(ref __result,__result.Length+1);
        __result[__result.Length-1]=sites.Tab;
    }
}

[HarmonyPatch(typeof(NewUnitPanel),"SetActiveButton")]
static class LeaveSiteTab {
    static void Prefix(NewUnitPanel __instance,Button __0){
        if(__instance.TryGetComponent<SiteMenu>(out var sites) && sites.Tab && sites.Tab!=__0 && sites.TabSelected)
            sites.Release(true);
    }
}

[HarmonyPatch(typeof(NewUnitPanel),"UnitTypeChanged")]
static class SiteChoice {
    static bool Prefix(NewUnitPanel __instance,int __0){
        if(!__instance.TryGetComponent<SiteMenu>(out var sites)||!sites.TabSelected)return true;
        sites.Choose(__0);
        return false;
    }
}

// In 0.35 the native scroll quantum is max(scrollStep, AngleSnapStep).
// Scope overrides to a single cursor move. The finalizer also runs on failure.
[HarmonyPatch(typeof(UnitSelection),"MoveCursorTransforms")]
static class SiteWheel {
    internal struct SavedStep {internal EditorHandle handle; internal float step;}
    static void Prefix(UnitSelection __instance,IPlacingMenu ___placingMenu,out SavedStep __state){
        __state=default;
        if(!(___placingMenu is SiteMenu))return;
        var h=__instance.handle;
        if(!h || (h.AngleSnapStep<=0 && !MissionEditorInput.Isctrl))return;
        __state=new SavedStep{handle=h,step=h.scrollStep};
        h.scrollStep=h.AngleSnapStep>0?h.AngleSnapStep:1f;
    }
    static void Finalizer(SavedStep __state){
        if(__state.handle)__state.handle.scrollStep=__state.step;
    }
}

internal sealed partial class SiteMenu {
    static readonly AccessTools.FieldRef<NewUnitPanel,Button> ActiveButton=AccessTools.FieldRefAccess<NewUnitPanel,Button>("activeButton");
    static readonly AccessTools.FieldRef<UnitSelection,float> Yaw=AccessTools.FieldRefAccess<UnitSelection,float>("placementYaw");
    static readonly Action<NewUnitPanel,Button> SelectButton=AccessTools.MethodDelegate<Action<NewUnitPanel,Button>>(AccessTools.Method(typeof(NewUnitPanel),"SetActiveButton"));
    internal Button Tab {get;private set;}
    internal bool TabSelected=>Tab && panel && ActiveButton(panel)==Tab;
    int selected;
    TMP_InputField heading;
    GameObject headingRow,contentRow;
    TMP_Text contents;
    float displayed=float.NaN;

    void Enter(){
        if(!panel || !UnitSelection.i)return;
        if(chooser.IsExpanded)chooser.Hide();
        var owner=Active(UnitSelection.i);
        if(owner!=null && !ReferenceEquals(owner,this))owner.CancelPlace();
        if(!panel || !chooser)return;
        SelectButton(panel,Tab);
        chooser.options.Clear();
        foreach(var plan in Catalog.Menu)chooser.options.Add(new TMP_Dropdown.OptionData(Catalog.MenuTitle(plan)));
        chooser.interactable=true;
        chooser.SetValueWithoutNotify(selected);
        chooser.RefreshShownValue();
        Choose(selected);
    }
    void ShowControls(){
        headingRow.SetActive(true);
        displayed=float.NaN;
        SiteNotice.Skipped(null);
        Describe();
        if(panel.isActiveAndEnabled && MissionEditor.i) MissionEditor.i.Tabs.RequestRebuild();
    }
    void HideControls(){
        if(headingRow)headingRow.SetActive(false);
        if(contentRow)contentRow.SetActive(false);
        if(panel && panel.isActiveAndEnabled && MissionEditor.i) MissionEditor.i.Tabs.RequestRebuild();
    }
    float Angle(){
        var s=UnitSelection.i;
        return Mathf.Repeat(s.handle.SnapAngle(Yaw(s)),360);
    }
    void SyncHeading(Transform cursor){
        var a=Angle();
        // A site's yaw is horizontal, independent of the editor camera. Fit
        // computes a separate slope and rotation for each footprint.
        cursor.rotation=Quaternion.Euler(0,a,0);
        if(heading.isFocused || a==displayed)return;
        displayed=a;
        heading.SetTextWithoutNotify(a.ToString("0.###",CultureInfo.InvariantCulture));
    }
    void Turn(string input){
        if(!Owns||fit==null)return;
        if(!heading.wasCanceled && float.TryParse(input.Trim().Replace(',','.'),NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,out float degrees) && !float.IsNaN(degrees) && !float.IsInfinity(degrees)){
            var s=UnitSelection.i;
            Yaw(s)=s.handle.SnapAngle(Mathf.Repeat(degrees%360f,360f));
        }
        displayed=float.NaN;
        heading.SetTextWithoutNotify(Angle().ToString("0.###",CultureInfo.InvariantCulture));
        MoveCursor(UnitSelection.i.placementTransform);
    }
    void AddControls(NewUnitPanel p,TMP_Dropdown side){
        var tabs=p.GetTabButtons();
        var donor=tabs[tabs.Length-1];
        var row=donor.transform.parent;
        var spacing=row.GetComponent<HorizontalLayoutGroup>().spacing;
        float width=(tabs.Sum(b=>((RectTransform)b.transform).rect.width)-spacing)/(tabs.Length+1);
        var position=p.GetComponentInChildren<Vector3DataField>(true);
        var label=side.transform.parent.Find("Label").GetComponent<TMP_Text>();
        var input=position.GetComponentInChildren<TMP_InputField>(true);
        SiteNotice.Bind(p,label);
        headingRow=OptionRow("Heading",label);
        headingRow.transform.SetSiblingIndex(position.transform.GetSiblingIndex()+1);
        heading=Instantiate(input,headingRow.transform,false);
        heading.name="Heading input";
        AlignValue(heading.GetComponent<LayoutElement>());
        heading.contentType=TMP_InputField.ContentType.DecimalNumber;
        heading.lineType=TMP_InputField.LineType.SingleLine;
        heading.characterLimit=12;
        heading.readOnly=false;
        heading.interactable=true;
        heading.onEndEdit=new TMP_InputField.SubmitEvent();
        heading.onValueChanged=new TMP_InputField.OnChangeEvent();
        heading.onEndEdit.AddListener(Turn);
        contentRow=OptionRow("Contents",label);
        contents=Instantiate(chooser.captionText,contentRow.transform,false);
        contents.name="Units and price";
        contents.alignment=TextAlignmentOptions.MidlineLeft;
        contents.raycastTarget=false;
        contents.textWrappingMode=TextWrappingModes.NoWrap;
        contents.overflowMode=TextOverflowModes.Ellipsis;
        AlignValue(contents.gameObject.AddComponent<LayoutElement>());
        var rowLayout=contentRow.GetComponent<HorizontalLayoutGroup>();
        rowLayout.childControlHeight=rowLayout.childForceExpandHeight=true;

        Tab=Instantiate(donor,row,false);
        Tab.name="PALA Sites";
        Tab.onClick=new Button.ButtonClickedEvent();
        Tab.onClick.AddListener(Enter);
        if(Tab.TryGetComponent<ShowHoverText>(out var tip))tip.SetText("PALA Sites");
        Tab.image.color=AccessTools.FieldRefAccess<NewUnitPanel,Color>("normal")(p);
        var image=Tab.transform.Find("Image") as RectTransform;
        image.GetComponent<Image>().enabled=false;
        var glyph=new GameObject("Site",typeof(RectTransform),typeof(SiteGlyph)){layer=image.gameObject.layer};
        var rt=(RectTransform)glyph.transform;
        rt.SetParent(image,false);rt.anchorMin=Vector2.zero;rt.anchorMax=Vector2.one;
        rt.offsetMin=rt.offsetMax=Vector2.zero;
        glyph.GetComponent<SiteGlyph>().raycastTarget=false;
        if(width>0){
            foreach(var b in tabs)((RectTransform)b.transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,width);
            ((RectTransform)Tab.transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,width);
        }
        LayoutRebuilder.MarkLayoutForRebuild((RectTransform)p.transform);
    }
    void AlignValue(LayoutElement field){
        var source=chooser.GetComponent<LayoutElement>();
        field.minWidth=source.minWidth;field.preferredWidth=source.preferredWidth;
        field.flexibleWidth=source.flexibleWidth;
        field.layoutPriority=source.layoutPriority;
    }
    static GameObject OptionRow(string title,TMP_Text label){
        var parent=label.transform.parent;
        var donor=parent.GetComponent<HorizontalLayoutGroup>();
        var go=new GameObject(title,typeof(RectTransform),typeof(HorizontalLayoutGroup)){layer=parent.gameObject.layer};
        go.SetActive(false);
        var rt=(RectTransform)go.transform;
        rt.SetParent(parent.parent,false);
        rt.sizeDelta=((RectTransform)parent).sizeDelta;
        var layout=go.GetComponent<HorizontalLayoutGroup>();
        layout.padding=donor.padding;layout.spacing=donor.spacing;
        layout.childAlignment=donor.childAlignment;
        layout.childControlHeight=donor.childControlHeight;
        layout.childControlWidth=donor.childControlWidth;
        layout.childForceExpandHeight=donor.childForceExpandHeight;
        layout.childForceExpandWidth=donor.childForceExpandWidth;
        Instantiate(label,rt,false).text=title;
        return go;
    }
    void Describe(){
        if(fit.Defs.Any(d=>!d)){contentRow.SetActive(false);return;}
        var units=fit.Defs.Where(d=>d is VehicleDefinition).GroupBy(d=>d).ToArray();
        if(units.Length==0){contentRow.SetActive(false);return;}
        // Price is read once on selection. Include every saved object and use
        // compact stock designations only if the full vehicle names won't fit.
        var cost=UnitConverter.ValueReading(fit.Defs.Sum(d=>d.value));
        string Line(bool compact)=>string.Join("   ",units.Select(g=>{
            var name=g.Key.unitName;
            string code=name.Split(' ')[0];
            if(compact)name=code;
            else if(code.StartsWith("T9K") && name.Length>code.Length)name=name.Substring(code.Length+1);
            return g.Count()>1?g.Count()+"× "+name:name;
        }))+"     "+cost;
        var line=Line(false);
        float width=((RectTransform)chooser.transform).rect.width;
        if(contents.GetPreferredValues(line).x>width)line=Line(true);
        if(contents.GetPreferredValues(line).x>width) {
            contents.text="T9K   "+string.Join("  ",units.Select(g=>(g.Count()>1?g.Count()+"×":"")+g.Key.unitName.Split(' ')[0].Replace("T9K","")))+"    "+cost;
        }else contents.text=line;
        contentRow.SetActive(contents.GetPreferredValues(contents.text).x<=width);
    }
}

// A white site sign at the same scale as the game's other tab glyphs.
internal sealed class SiteGlyph:MaskableGraphic {
    protected override void OnPopulateMesh(VertexHelper vh){
        vh.Clear();
        var r=GetPixelAdjustedRect();
        float scale=Mathf.Min(r.width,r.height)/48;
        void Box(Vector2 a,Vector2 b,float weight){
            var d=b-a;
            var v=new Vector2(-d.y,d.x).normalized*(weight*.5f);
            int i=vh.currentVertCount;
            void Vertex(Vector2 p)=>vh.AddVert(r.center+p*scale,color,Vector2.zero);
            Vertex(a+v);Vertex(b+v);Vertex(b-v);Vertex(a-v);
            vh.AddTriangle(i,i+1,i+2);vh.AddTriangle(i+2,i+3,i);
        }
        Vector2 Edge(int i,float radius){
            float a=(-20+i*220f/36f)*Mathf.Deg2Rad;
            return new Vector2(radius*Mathf.Cos(a),radius*Mathf.Sin(a)-2);
        }
        for(int i=0;i<36;i++){
            Box(Edge(i,20),Edge(i+1,20),3.25f);
            if(i>=5&&i<31)Box(Edge(i,16),Edge(i+1,16),1.3f);
        }
        Box(new Vector2(0,-18),new Vector2(0,7),2.4f);
        for(int sign=-1;sign<=1;sign+=2){
            Box(new Vector2(0,-10),new Vector2(10*sign,-4),2.3f);
            Box(new Vector2(10*sign-3,0),new Vector2(10*sign+3,0),6);
        }
        Box(new Vector2(-3.4f,8),new Vector2(3.4f,8),6.8f);
    }
}

// One passive status line on the editor canvas. It outlives the New panel
// because the player may rotate a saved selection without opening that panel.
internal static class SiteNotice {
    static RectTransform bar;
    static TextMeshProUGUI label;
    static string placement,skipped;
    static float until;
    internal static void Clear(){
        if(bar)Object.Destroy(bar.gameObject);
        bar=null;label=null;
        placement=skipped=null;
    }
    static void Make(Component owner,TMP_Text sample){
        if(bar || !owner)return;
        var canvas=owner.GetComponentInParent<Canvas>();
        if(!canvas)return;
        var go=new GameObject("Site notice",typeof(RectTransform),typeof(Image)){layer=canvas.gameObject.layer};
        bar=(RectTransform)go.transform;
        bar.SetParent(canvas.rootCanvas.transform,false);
        bar.anchorMin=bar.anchorMax=new Vector2(.5f,0);
        bar.anchoredPosition=new Vector2(0,65);
        var background=go.GetComponent<Image>();
        background.raycastTarget=false;
        background.color=new Color32(57,57,57,224);
        label=new GameObject("Reason",typeof(RectTransform),typeof(TextMeshProUGUI)){layer=go.layer}.GetComponent<TextMeshProUGUI>();
        var text=label.rectTransform;
        text.SetParent(bar,false);
        text.anchorMin=Vector2.zero;text.anchorMax=Vector2.one;
        text.offsetMin=new Vector2(12,0);text.offsetMax=new Vector2(-12,0);
        if(sample && sample.font)label.font=sample.font;
        label.color=Color.white;
        label.fontSize=18;
        label.alignment=TextAlignmentOptions.Center;
        label.richText=false;
        label.raycastTarget=false;
        label.textWrappingMode=TextWrappingModes.NoWrap;
        label.overflowMode=TextOverflowModes.Ellipsis;
        go.SetActive(false);
    }
    internal static void Bind(NewUnitPanel panel,TMP_Text sample){
        Make(panel,sample);
        if(bar && panel.TryGetComponent<Image>(out var background))
            bar.GetComponent<Image>().color=background.color;
    }
    internal static void Place(string reason){
        if(placement==reason)return;
        placement=reason;
        Refresh();
    }
    internal static void Skipped(string why){
        if(string.IsNullOrEmpty(why)){
            if(skipped==null)return;
            skipped=null;
        }else{
            skipped="Terrain fit skipped. "+why;
            until=Time.unscaledTime+3;
        }
        Refresh();
    }
    internal static void Tick(){
        if(!MissionEditor.i){
            if(bar || placement!=null || skipped!=null)Clear();
        }else if(skipped!=null && Time.unscaledTime>until)Skipped(null);
    }
    static void Refresh(){
        string reason=placement??skipped;
        if(!bar && reason!=null && MissionEditor.i)
            Make(MissionEditor.i,MissionEditor.i.GetComponentInChildren<TMP_Text>(true));
        if(!bar)return;
        var show=!string.IsNullOrEmpty(reason);
        if(show && label.text!=reason){
            label.text=reason;
            bar.sizeDelta=new Vector2(Mathf.Min(label.GetPreferredValues(reason).x+30,1000),36);
        }
        bar.gameObject.SetActive(show);
    }
}
