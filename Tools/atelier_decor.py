"""Décor de l'atelier (étape 5) : textures, matériaux et prefab Atelier.

Usage : python Tools/atelier_decor.py <dossier_telechargements_polyhaven> [--prefab]

ATTENTION : Atelier.prefab a ensuite été modifié à la main dans Unity
(extincteur en primitives remplacé par le modèle Poly Haven). Le prefab n'est
donc réécrit qu'avec --prefab, ce qui effacerait ces modifications.

Le dossier de téléchargement contient un sous-dossier par ressource Poly Haven
(CC0), en résolution 1K : modèles FBX + diff (jpg), nor_gl (png), arm (jpg).

Le script écrit, dans Assets/CEIM/Decor/ :
- Models/      les FBX copiés tels quels (Unity crée leurs .meta) ;
- Textures/    diff et normal copiées ; « _ms » = carte métallique/lissé
               d'URP (R = métal, A = 1 - rugosité) calculée depuis « arm » ;
- Materials/   un matériau URP Lit par surface ;
- Atelier.prefab  la pièce (parois, plafond, établi, servante, armoire
               électrique, porte, extincteur, tuyauteries, néons) et des
               emplacements vides « ..._Ici » où glisser les modèles FBX.

Coordonnées : salle de 5 x 5 m centrée sur Station (x = 0, z = 0,45), hauteur
3,2 m. Tous les objets sont à plus de 1,5 m de la station en x ou en z : hors
d'une zone de marche de 3 x 3 m. Aucun collider, aucune ombre portée
(m_CastShadows = 0) : l'éclairage de la pièce et du fantôme ne change pas.
Static Batching coché (m_StaticEditorFlags = 4).

Relancer le script réécrit les fichiers générés (mêmes GUID) : une modification
faite à la main dans Unity sur ces fichiers serait perdue.
"""
import os
import shutil
import sys
import uuid

from PIL import Image

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
DECOR = os.path.join(ROOT, "Assets", "CEIM", "Decor")
URP_LIT = "933532a4fcc9baf4fa0491de14d08ed7"
BUILTIN = "0000000000000000e000000000000000"
CUBE, CYLINDER = 10202, 10206
NS = uuid.UUID("6f1c2d1e-0000-4000-8000-000000000ce1")


def guid(name):
    return uuid.uuid5(NS, name).hex


def fid(name):
    return uuid.uuid5(NS, "fid:" + name).int % (2**62) + 1000


# --------------------------------------------------------------- textures
TEXTURE_META = """fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
    sRGBTexture: {srgb}
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 1024
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 2
    mipBias: 0
    wrapU: 0
    wrapV: 0
    wrapW: 0
  nPOTScale: 1
  lightmap: 0
  compressionQuality: 50
  spriteMode: 0
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 0
  spriteTessellationDetail: -1
  textureType: {ttype}
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 1024
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    customData:
    physicsShape: []
    bones: []
    spriteID:
    internalID: 0
    vertices: []
    indices:
    edges: []
    weights: []
    secondaryTextures: []
    spriteCustomMetadata:
      entries: []
    nameFileIdTable: {{}}
  mipmapLimitGroupName:
  pSDRemoveMatte: 0
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def write_meta(path, ttype, srgb):
    g = guid(os.path.basename(path))
    with open(path + ".meta", "w", encoding="utf8", newline="\n") as f:
        f.write(TEXTURE_META.format(guid=g, ttype=ttype, srgb=srgb))
    return g


def import_textures(src, asset, diff, nor, arm, name, opacity=None):
    """Copie diff et normal, calcule la carte _ms ; renvoie les 3 GUID.
    opacity : carte d'opacité placée dans l'alpha de diff (fichier PNG)."""
    dst = os.path.join(DECOR, "Textures")
    os.makedirs(dst, exist_ok=True)
    d = os.path.join(dst, name + ("_diff.png" if opacity else "_diff.jpg"))
    n = os.path.join(dst, name + "_nor.png")
    m = os.path.join(dst, name + "_ms.png")
    if opacity:
        rgb = Image.open(os.path.join(src, asset, diff)).convert("RGB")
        a = Image.open(os.path.join(src, asset, opacity)).convert("L").resize(rgb.size)
        Image.merge("RGBA", (*rgb.split(), a)).save(d)
    else:
        shutil.copyfile(os.path.join(src, asset, diff), d)
    shutil.copyfile(os.path.join(src, asset, nor), n)
    _, rough, metal = Image.open(os.path.join(src, asset, arm)).convert("RGB").split()
    smooth = rough.point(lambda v: 255 - v)
    black = Image.new("L", rough.size, 0)
    Image.merge("RGBA", (metal, black, black, smooth)).save(m)
    return write_meta(d, 0, 1), write_meta(n, 1, 0), write_meta(m, 0, 0)


# -------------------------------------------------------------- matériaux
def tex(name, g, tiling):
    ref = "{fileID: 2800000, guid: %s, type: 3}" % g if g else "{fileID: 0}"
    return ("    - %s:\n        m_Texture: %s\n        m_Scale: {x: %g, y: %g}\n"
            "        m_Offset: {x: 0, y: 0}\n" % (name, ref, tiling[0], tiling[1]))


def material(name, color, metallic=0.0, smooth=0.3, maps=None, tiling=(1, 1), emission=None,
             alpha_clip=False, alpha=None):
    """alpha_clip : découpe selon l'alpha de la texture (étiquette).
    alpha : surface transparente d'opacité 'alpha' (vitre)."""
    base, nor, ms = maps if maps else (None, None, None)
    kw = []
    if nor:
        kw.append("_NORMALMAP")
    if ms:
        kw.append("_METALLICSPECGLOSSMAP")
    if emission:
        kw.append("_EMISSION")
    if alpha_clip:
        kw.append("_ALPHATEST_ON")
    if alpha is not None:
        kw.append("_SURFACE_TYPE_TRANSPARENT")
    a = 1 if alpha is None else alpha
    rtype, queue = ("Transparent", 3000) if alpha is not None else (
        ("TransparentCutout", 2450) if alpha_clip else ("Opaque", -1))
    src_b, dst_b, zw = (5, 10, 0) if alpha is not None else (1, 0, 1)
    texs = "".join([
        tex("_BaseMap", base, tiling), tex("_BumpMap", nor, tiling),
        tex("_EmissionMap", None, (1, 1)), tex("_MainTex", base, tiling),
        tex("_MetallicGlossMap", ms, tiling), tex("_OcclusionMap", None, (1, 1)),
    ])
    r, g, b = color
    e = emission or (0, 0, 0)
    body = f"""%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!21 &2100000
Material:
  serializedVersion: 8
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: {name}
  m_Shader: {{fileID: 4800000, guid: {URP_LIT}, type: 3}}
  m_Parent: {{fileID: 0}}
  m_ModifiedSerializedProperties: 0
  m_ValidKeywords: [{', '.join(kw)}]
  m_InvalidKeywords: []
  m_LightmapFlags: {2 if emission else 4}
  m_EnableInstancingVariants: 0
  m_DoubleSidedGI: 0
  m_CustomRenderQueue: {queue}
  stringTagMap:
    RenderType: {rtype}
  disabledShaderPasses:
  - MOTIONVECTORS
  m_LockedProperties:
  m_SavedProperties:
    serializedVersion: 3
    m_TexEnvs:
{texs}    m_Ints: []
    m_Floats:
    - _AlphaClip: {1 if alpha_clip else 0}
    - _Blend: 0
    - _BumpScale: 1
    - _Cull: 2
    - _Cutoff: 0.5
    - _DstBlend: {dst_b}
    - _EnvironmentReflections: 1
    - _Metallic: {metallic}
    - _OcclusionStrength: 1
    - _QueueOffset: 0
    - _ReceiveShadows: 1
    - _Smoothness: {smooth}
    - _SmoothnessTextureChannel: 0
    - _SpecularHighlights: 1
    - _SrcBlend: {src_b}
    - _Surface: {0 if alpha is None else 1}
    - _WorkflowMode: 1
    - _XRMotionVectorsPass: 1
    - _ZWrite: {zw}
    m_Colors:
    - _BaseColor: {{r: {r}, g: {g}, b: {b}, a: {a}}}
    - _Color: {{r: {r}, g: {g}, b: {b}, a: {a}}}
    - _EmissionColor: {{r: {e[0]}, g: {e[1]}, b: {e[2]}, a: 1}}
  m_BuildTextureStacks: []
  m_AllowLocking: 1
"""
    dst = os.path.join(DECOR, "Materials")
    os.makedirs(dst, exist_ok=True)
    path = os.path.join(dst, name + ".mat")
    with open(path, "w", encoding="utf8", newline="\n") as f:
        f.write(body)
    g = guid("mat:" + name)
    with open(path + ".meta", "w", encoding="utf8", newline="\n") as f:
        f.write(f"fileFormatVersion: 2\nguid: {g}\nNativeFormatImporter:\n  externalObjects: {{}}\n"
                f"  mainObjectFileID: 2100000\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n")
    return g


# ------------------------------------------------------------------ prefab
ROT_Y90 = (0, 0.7071068, 0, 0.7071068)
ROT_Y_90 = (0, -0.7071068, 0, 0.7071068)
ROT_X90 = (0.7071068, 0, 0, 0.7071068)
ROT_Z90 = (0, 0, 0.7071068, 0.7071068)
IDENT = (0, 0, 0, 1)


class Node:
    count = 0  # ordre de création : identifiants stables d'un lancement à l'autre

    def __init__(self, name, pos=(0, 0, 0), rot=IDENT, scale=(1, 1, 1), mesh=None, mat=None):
        self.name, self.pos, self.rot, self.scale = name, pos, rot, scale
        self.mesh, self.mat, self.children = mesh, mat, []
        Node.count += 1
        self.key = f"{Node.count}:{name}"
        self.go, self.tr = fid("go:" + self.key), fid("tr:" + self.key)

    def add(self, *nodes):
        self.children.extend(nodes)
        return self


def v3(v):
    return "{x: %g, y: %g, z: %g}" % v


def emit(node, parent, out):
    comps = [node.tr] + ([fid("mf:" + node.key), fid("mr:" + node.key)] if node.mesh else [])
    out.append(f"""--- !u!1 &{node.go}
GameObject:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  serializedVersion: 6
  m_Component:
""" + "".join(f"  - component: {{fileID: {c}}}\n" for c in comps) + f"""  m_Layer: 0
  m_Name: {node.name}
  m_TagString: Untagged
  m_Icon: {{fileID: 0}}
  m_NavMeshLayer: 0
  m_StaticEditorFlags: 4
  m_IsActive: 1
--- !u!4 &{node.tr}
Transform:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {node.go}}}
  serializedVersion: 2
  m_LocalRotation: {{x: {node.rot[0]}, y: {node.rot[1]}, z: {node.rot[2]}, w: {node.rot[3]}}}
  m_LocalPosition: {v3(node.pos)}
  m_LocalScale: {v3(node.scale)}
  m_ConstrainProportionsScale: 0
  m_Children:{'' if node.children else ' []'}
""" + "".join(f"  - {{fileID: {c.tr}}}\n" for c in node.children) + f"""  m_Father: {{fileID: {parent}}}
  m_LocalEulerAnglesHint: {{x: 0, y: 0, z: 0}}
""")
    if node.mesh:
        out.append(f"""--- !u!33 &{fid('mf:' + node.key)}
MeshFilter:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {node.go}}}
  m_Mesh: {{fileID: {node.mesh}, guid: {BUILTIN}, type: 0}}
--- !u!23 &{fid('mr:' + node.key)}
MeshRenderer:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {node.go}}}
  m_Enabled: 1
  m_CastShadows: 0
  m_ReceiveShadows: 1
  m_DynamicOccludee: 1
  m_StaticShadowCaster: 0
  m_MotionVectors: 1
  m_LightProbeUsage: 1
  m_ReflectionProbeUsage: 1
  m_RayTracingMode: 2
  m_RayTraceProcedural: 0
  m_RayTracingAccelStructBuildFlagsOverride: 0
  m_RayTracingAccelStructBuildFlags: 1
  m_SmallMeshCulling: 1
  m_ForceMeshLod: -1
  m_MeshLodSelectionBias: 0
  m_RenderingLayerMask: 1
  m_RendererPriority: 0
  m_Materials:
  - {{fileID: 2100000, guid: {node.mat}, type: 2}}
  m_StaticBatchInfo:
    firstSubMesh: 0
    subMeshCount: 0
  m_StaticBatchRoot: {{fileID: 0}}
  m_ProbeAnchor: {{fileID: 0}}
  m_LightProbeVolumeOverride: {{fileID: 0}}
  m_ScaleInLightmap: 1
  m_ReceiveGI: 1
  m_PreserveUVs: 0
  m_IgnoreNormalsForChartDetection: 0
  m_ImportantGI: 0
  m_StitchLightmapSeams: 1
  m_SelectedEditorRenderState: 3
  m_MinimumChartSize: 4
  m_AutoUVMaxDistance: 0.5
  m_AutoUVMaxAngle: 89
  m_LightmapParameters: {{fileID: 0}}
  m_GlobalIlluminationMeshLod: 0
  m_SortingLayerID: 0
  m_SortingLayer: 0
  m_SortingOrder: 0
  m_MaskInteraction: 0
  m_AdditionalVertexStreams: {{fileID: 0}}
""")
    for c in node.children:
        emit(c, node.tr, out)


def build_prefab(m):
    """m : dictionnaire nom de matériau -> GUID. Positions en mètres (monde)."""
    zc = 0.45  # centre de la station
    box = lambda n, p, s, mat, r=IDENT: Node(n, p, r, s, CUBE, m[mat])
    cyl = lambda n, p, s, mat, r=IDENT: Node(n, p, r, s, CYLINDER, m[mat])

    structure = Node("Structure").add(
        box("Paroi_Avant", (0, 1.6, zc + 2.55), (5.2, 3.2, 0.1), "Atelier_Enduit"),
        box("Paroi_Arriere", (0, 1.6, zc - 2.55), (5.2, 3.2, 0.1), "Atelier_Brique"),
        box("Paroi_Gauche", (-2.55, 1.6, zc), (5.2, 3.2, 0.1), "Atelier_Brique", ROT_Y90),
        box("Paroi_Droite", (2.55, 1.6, zc), (5.2, 3.2, 0.1), "Atelier_Brique", ROT_Y90),
        box("Plafond", (0, 3.25, zc), (5.2, 0.1, 5.2), "Atelier_Plafond"),
    )

    # Établi contre la paroi gauche (x de -2,5 à -1,8), 2 m de long.
    ez = 0.7
    etabli = Node("Etabli").add(
        box("Plateau", (-2.15, 0.88, ez), (0.7, 0.05, 2.0), "Bois_Etabli"),
        box("Tablette_Basse", (-2.15, 0.2, ez), (0.62, 0.03, 1.9), "Metal_Gris"),
        *[box(f"Pied_{i + 1}", (x, 0.4275, z), (0.06, 0.855, 0.06), "Metal_Gris")
          for i, (x, z) in enumerate([(-2.45, ez - 0.95), (-1.85, ez - 0.95),
                                      (-2.45, ez + 0.95), (-1.85, ez + 0.95)])],
        box("Panneau_Outils", (-2.49, 1.5, ez), (0.02, 0.9, 1.9), "Panneau_Perfore"),
        Node("Perceuse_Ici", (-2.15, 0.905, ez + 0.5)),
    )

    # Servante d'atelier (rouge) sous le coffre à outils, paroi gauche.
    servante = Node("Servante").add(
        box("Caisson", (-2.18, 0.45, -1.2), (0.45, 0.8, 0.72), "Metal_Rouge"),
        *[box(f"Poignee_{i + 1}", (-1.95, y, -1.2), (0.02, 0.02, 0.4), "Metal_Gris")
          for i, y in enumerate([0.75, 0.55, 0.3])],
        Node("Coffre_Ici", (-2.18, 0.85, -1.2)),
    )

    armoire = Node("Armoire_Electrique").add(
        box("Caisson", (2.37, 1.3, 2.3), (0.25, 1.0, 0.7), "Armoire_Grise"),
        box("Pictogramme", (2.24, 1.6, 2.3), (0.01, 0.15, 0.15), "Jaune_Securite"),
    )

    porte = Node("Porte").add(
        box("Battant", (1.2, 1.05, zc - 2.48), (1.0, 2.1, 0.06), "Porte_Metal"),
        box("Poignee", (0.8, 1.0, zc - 2.43), (0.12, 0.03, 0.03), "Metal_Gris"),
    )

    extincteur = Node("Extincteur").add(
        cyl("Corps", (-0.6, 0.55, zc - 2.38), (0.16, 0.25, 0.16), "Metal_Rouge"),
        cyl("Tete", (-0.6, 0.84, zc - 2.38), (0.06, 0.04, 0.06), "Noir"),
        box("Panneau", (-0.6, 1.35, zc - 2.495), (0.25, 0.25, 0.01), "Metal_Rouge"),
    )

    rangement = Node("Rangement").add(
        Node("Etagere_Ici", (2.2, 0, 0.9), ROT_Y_90),
        Node("Fut_1_Ici", (2.1, 0, -0.6)),
        Node("Fut_2_Ici", (2.15, 0, -1.3)),
    )

    # Tuyauteries droites, en haut des parois (pas de coude : ce serait un
    # repère d'orientation pour la pièce).
    tuyaux = Node("Tuyauteries").add(
        cyl("Tuyau_Eau_Gauche", (-2.35, 2.75, zc), (0.12, 2.5, 0.12), "Tuyau_Vert", ROT_X90),
        cyl("Tuyau_Gaz_Gauche", (-2.38, 2.5, zc), (0.07, 2.5, 0.07), "Tuyau_Jaune", ROT_X90),
        cyl("Tuyau_Eau_Arriere", (0, 2.9, zc - 2.35), (0.12, 2.5, 0.12), "Tuyau_Vert", ROT_Z90),
    )

    neons = Node("Neons").add(*[
        box(f"Neon_{i + 1}", (x, 3.18, zc + z), (0.15, 0.04, 1.2), "Neon")
        for i, (x, z) in enumerate([(-1.2, -1.0), (1.2, -1.0), (-1.2, 1.0), (1.2, 1.0)])
    ])

    mobilier = Node("Mobilier").add(etabli, servante, armoire, porte, extincteur, rangement)
    root = Node("Atelier").add(structure, mobilier, tuyaux, neons)

    out = ["%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n"]
    emit(root, 0, out)
    path = os.path.join(DECOR, "Atelier.prefab")
    with open(path, "w", encoding="utf8", newline="\n") as f:
        f.write("".join(out))
    with open(path + ".meta", "w", encoding="utf8", newline="\n") as f:
        f.write(f"fileFormatVersion: 2\nguid: {guid('prefab:Atelier')}\nPrefabImporter:\n"
                f"  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n")


# -------------------------------------------------------------------- main
def main(src):
    os.makedirs(os.path.join(DECOR, "Models"), exist_ok=True)
    models = {  # dossier Poly Haven -> (nom dans Unity, préfixe des cartes)
        "old_drill_press": ("Perceuse", "old_drill_press"),
        "metal_tool_chest": ("Coffre_Outils", "metal_tool_chest"),
        "steel_frame_shelves_01": ("Etagere", "steel_frame_shelves_01"),
        "Barrel_01": ("Fut", "Barrel_01_oxide_green"),
    }
    m = {}
    for asset, (name, pre) in models.items():
        shutil.copyfile(os.path.join(src, asset, asset + "_1k.fbx"),
                        os.path.join(DECOR, "Models", name + ".fbx"))
        maps = import_textures(src, asset, pre + "_diff_1k.jpg", pre + "_nor_gl_1k.png",
                               pre + "_arm_1k.jpg", name)
        m[name] = material(name, (1, 1, 1), 1, 1, maps)

    sol = import_textures(src, "garage_floor", "garage_floor_diff_1k.jpg",
                          "garage_floor_nor_gl_1k.png", "garage_floor_arm_1k.jpg", "Sol_Beton")
    brique = import_textures(src, "factory_brick", "factory_brick_diff_1k.jpg",
                             "factory_brick_nor_gl_1k.png", "factory_brick_arm_1k.jpg", "Brique")
    enduit = import_textures(src, "plastered_wall_04", "plastered_wall_04_diff_1k.jpg",
                             "plastered_wall_04_nor_gl_1k.png", "plastered_wall_04_arm_1k.jpg", "Enduit")
    m["Atelier_Sol"] = material("Atelier_Sol", (1, 1, 1), 1, 1, sol, (5, 5))  # Plane 10 m : 2 m par motif
    m["Atelier_Brique"] = material("Atelier_Brique", (1, 1, 1), 1, 1, brique, (2.5, 1.6))
    m["Atelier_Enduit"] = material("Atelier_Enduit", (0.75, 0.77, 0.78), 1, 1, enduit, (2.5, 1.6))

    plain = {  # nom : (couleur, métal, lissé)
        "Atelier_Plafond": ((0.55, 0.55, 0.55), 0, 0.1),
        "Bois_Etabli": ((0.55, 0.38, 0.22), 0, 0.3),
        "Metal_Gris": ((0.35, 0.37, 0.4), 0.6, 0.4),
        "Metal_Rouge": ((0.7, 0.08, 0.06), 0.3, 0.5),
        "Panneau_Perfore": ((0.72, 0.65, 0.52), 0, 0.2),
        "Armoire_Grise": ((0.78, 0.78, 0.76), 0.3, 0.4),
        "Jaune_Securite": ((0.95, 0.75, 0.05), 0, 0.4),
        "Porte_Metal": ((0.25, 0.3, 0.35), 0.4, 0.4),
        "Noir": ((0.05, 0.05, 0.05), 0, 0.3),
        "Tuyau_Vert": ((0.15, 0.45, 0.25), 0.3, 0.5),
        "Tuyau_Jaune": ((0.9, 0.7, 0.1), 0.3, 0.5),
    }
    for name, (c, met, sm) in plain.items():
        m[name] = material(name, c, met, sm)
    m["Neon"] = material("Neon", (1, 1, 1), 0, 0.5, emission=(2, 2, 2))

    # Extincteur (Poly Haven korean_fire_extinguisher_01) : 3 matériaux.
    ext, pre = "korean_fire_extinguisher_01", "korean_fire_extinguisher_01_"
    shutil.copyfile(os.path.join(src, ext, ext + "_1k.fbx"),
                    os.path.join(DECOR, "Models", "Extincteur.fbx"))
    body = import_textures(src, ext, pre + "body_diff_1k.jpg", pre + "body_nor_gl_1k.png",
                           pre + "body_arm_1k.jpg", "Extincteur_Corps")
    paper = import_textures(src, ext, pre + "paper_diff_1k.jpg", pre + "paper_nor_gl_1k.png",
                            pre + "paper_arm_1k.jpg", "Extincteur_Etiquette",
                            opacity=pre + "paper_opacity_1k.png")
    m["Extincteur_Corps"] = material("Extincteur_Corps", (1, 1, 1), 1, 1, body)
    m["Extincteur_Etiquette"] = material("Extincteur_Etiquette", (1, 1, 1), 1, 1, paper,
                                         alpha_clip=True)
    m["Extincteur_Vitre"] = material("Extincteur_Vitre", (0.85, 0.9, 0.95), 0, 0.9, alpha=0.3)

    if "--prefab" in sys.argv:
        build_prefab(m)
    print("Écrit dans", os.path.normpath(DECOR))


if __name__ == "__main__":
    main(sys.argv[1])
