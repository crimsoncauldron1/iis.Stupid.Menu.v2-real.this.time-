"""Build with Python 3.12 on Windows, UnityPy 1.25.2 and lz4 4.4.5.
Run python Resources/Shaders/BuildFurD3D11.py from the repository root.
Uses the project's own Unity 6000.2.9f1 outline bundle as the serialization template.
The Editor build script is an alternative for hosts with a licensed Unity editor.
"""
import argparse
import ctypes as ct
from copy import deepcopy
from pathlib import Path
import struct

import UnityPy
import lz4.block

RESOURCES = Path(__file__).resolve().parents[1]
SOURCE = RESOURCES / "Server/Shaders/GorillaFur.shader"
TARGET = RESOURCES / "Server/AssetBundles/gorillafur-v3"
TEMPLATE = RESOURCES / "Shaders/playeroutlines"
ASSET = "assets/shaders/gorillafur.shader"
KEYWORD = "IIMENU_STEREO_INSTANCING"
VERSION = 202012090


def blob_bytes(blob):
    methods = ct.cast(blob, ct.POINTER(ct.POINTER(ct.c_void_p))).contents
    address = ct.WINFUNCTYPE(ct.c_void_p, ct.c_void_p)(methods[3])(blob)
    size = ct.WINFUNCTYPE(ct.c_size_t, ct.c_void_p)(methods[4])(blob)
    data = ct.string_at(address, size)
    ct.WINFUNCTYPE(ct.c_ulong, ct.c_void_p)(methods[2])(blob)
    return data


def compile_shader(vertex, stereo):
    source = SOURCE.read_text().split("HLSLPROGRAM")[1].split("ENDHLSL")[0]
    source = "\n".join(s for s in source.splitlines() if not s.strip().startswith("#pragma"))
    defines = "#define FUR_D3D11 1\n"
    if vertex:
        defines += "#define FUR_VERTEX 1\n"
    if stereo:
        defines += f"#define {KEYWORD} 1\n"
    code = (defines + source).encode()
    compiler = ct.WinDLL("d3dcompiler_47")
    shader, messages = ct.c_void_p(), ct.c_void_p()
    result = compiler.D3DCompile(
        code, len(code), b"GorillaFur.shader", None, None,
        b"vert" if vertex else b"frag", b"vs_4_0" if vertex else b"ps_4_0",
        1 << 15, 0, ct.byref(shader), ct.byref(messages))
    if messages:
        print(blob_bytes(messages).decode())
    if result:
        raise RuntimeError("HLSL compilation failed")
    stripped = ct.c_void_p()
    # Unity stores resource bindings separately from shader reflection.
    binary = blob_bytes(shader)
    result = compiler.D3DStripShader(binary, len(binary), 1, ct.byref(stripped))
    if result:
        raise RuntimeError("DXBC strip failed")
    return blob_bytes(stripped)


def compile_variants(dump):
    binaries = {}
    for stereo in (False, True):
        for vertex in (True, False):
            stage = "vs" if vertex else "ps"
            mode = "stereo" if stereo else "mono"
            binary = compile_shader(vertex, stereo)
            binaries[vertex, stereo] = binary
            print(mode, stage, len(binary))
            if dump:
                dump.mkdir(exist_ok=True, parents=True)
                (dump / f"{mode}.{stage}.dxbc").write_bytes(binary)
    return binaries


def ints(*values):
    return struct.pack("<" + "I" * len(values), *values)


def string(value):
    return ints(len(value)) + value.encode("ascii") + bytes(-len(value) % 4)


def parameters(vertex, stereo):
    # Byte offsets match FurGlobals. Declare only the bindings read by this stage.
    matrices = [("_FurToWorld", 64), ("_WorldToHead", 128)] if vertex else []
    if vertex and not stereo:
        matrices.append(("unity_MatrixVP", 0))
    vectors = ([("_Drape", 192), ("_ShellParams", 208), ("_ViewPos", 224)] if vertex else
               [("_ShellParams", 208), ("_Tint", 240), ("_Coat_ST", 256), ("_Glow", 272), ("_GlowMap_ST", 288)])
    textures = ["_FaceMask"] if vertex else ["_Noise", "_FaceMask", "_Coat", "_GlowMap"]
    use_stereo = vertex and stereo
    data = ints(VERSION, 2 + use_stereo, 0, 0, 0, 0)
    data += string("$Globals") + ints(304, len(matrices) + len(vectors))
    for name, offset in vectors:
        data += string(name) + ints(0, 1, 4, 0, 0, offset)
    for name, offset in matrices:
        data += string(name) + ints(0, 4, 4, 1, 0, offset)
    data += ints(0)
    if use_stereo:
        data += string("UnityStereoViewBuffer") + ints(1056, 1)
        data += string("unity_StereoMatrixVP") + ints(0, 4, 4, 1, 2, 512, 0)
    data += ints(len(textures) + 1 + use_stereo)
    for slot, name in enumerate(textures):
        data += string(name) + ints(0, slot, slot, 4)
    data += string("$Globals") + ints(1, 0, 0)
    if use_stereo:
        data += string("UnityStereoViewBuffer") + ints(1, 1, 0)
    return data


def program(binary, vertex, stereo, keywords):
    dx_type = 15 if vertex else 17
    textures = 1 if vertex else 4
    buffers = 2 if vertex and stereo else 1
    data = ints(VERSION, dx_type, 0, 0, 0, 0, len(keywords))
    data += b"".join(string(name) for name in keywords)
    header = bytes([2, textures, buffers, textures]) + bytes(34)
    data += ints(len(header) + len(binary)) + header + binary + bytes(2)
    # Vertex channels: position, normal, UV0. ShaderLab TEXCOORD0 uses component 5.
    data += ints(19, 3, 0, 0, 1, 1, 4, 5) if vertex else ints(0, 0)
    return data


def property_info(name, kind, value):
    texture = kind == 4
    result = dict(m_Name=name, m_Description=name[1:], m_Type=kind, m_Attributes=[], m_Flags=0,
                  m_DefTexture=dict(m_TexDim=2 if texture else 1, m_DefaultName=value if texture else ""))
    for i in range(4):
        result[f"m_DefValue[{i}]"] = 0.0 if texture else value[i]
    return result


def set_programs(shader, render_pass, binaries):
    chunks = []
    render_pass["m_NameIndices"] = []
    empty = render_pass["progGeometry"]["m_CommonParameters"]
    for vertex in (True, False):
        stage = render_pass["progVertex" if vertex else "progFragment"]
        stage["m_CommonParameters"] = deepcopy(empty)
        stage["m_SerializedKeywordStateMask"] = list(range(6))
        progs, params = [], []
        for instancing in (False, True):
            for stereo in (False, True):
                keys = ([4] if stereo else []) + ([5] if instancing else [])
                keywords = [shader["m_ParsedForm"]["m_KeywordNames"][k] for k in keys]
                params.append(len(chunks))
                chunks.append(parameters(vertex, stereo))
                progs.append(dict(m_BlobIndex=len(chunks), m_KeywordIndices=keys, m_ShaderRequirements=4075,
                                  m_GpuProgramType=15 if vertex else 17))
                chunks.append(program(binaries[vertex, stereo], vertex, stereo, keywords))
        stage["m_PlayerSubPrograms"] = [[], [], [], progs]
        stage["m_ParameterBlobIndices"] = [[], [], [], params]

    table = ints(len(chunks))
    pos = 4 + 12 * len(chunks)
    for chunk in chunks:
        table += ints(pos, len(chunk), 0)
        pos += len(chunk)
    raw = table + b"".join(chunks)
    packed = lz4.block.compress(raw, store_size=False)
    shader.update(compressedBlob=list(packed), compressedLengths=[[len(packed)]], decompressedLengths=[[len(raw)]])


def package(binaries):
    env = UnityPy.load(str(TEMPLATE))
    obj = next(o for o in env.objects if o.type.name == "Shader" and
               o.read_typetree()["m_ParsedForm"]["m_Name"] == "iiMenu/PlayerOutline")
    file = obj.assets_file
    if file.unity_version != "6000.2.9f1":
        raise RuntimeError("Unexpected serialization version")
    shader = obj.read_typetree()
    form = shader["m_ParsedForm"]
    form["m_Name"] = "iiMenu/GorillaFur"
    form["m_KeywordNames"] = form["m_KeywordNames"][:4] + [KEYWORD, "INSTANCING_ON"]
    form["m_KeywordFlags"] = [0] * 6
    form["m_PropInfo"]["m_Props"] = [
        property_info("_Coat", 4, "white"), property_info("_GlowMap", 4, "black"),
        property_info("_Noise", 4, "black"), property_info("_FaceMask", 4, "black"),
        property_info("_Tint", 0, (1, 1, 1, 1)), property_info("_Glow", 0, (0, 0, 0, 0)),
        property_info("_ShellParams", 1, (0.012, 1, 16, 0))]
    sub = form["m_SubShaders"][0]
    render_pass = sub["m_Passes"][0]
    state = render_pass["m_State"]
    state["m_Tags"] = sub["m_Tags"] = {"tags": [("QUEUE", "AlphaTest"),
        ("RenderPipeline", "UniversalPipeline"), ("RenderType", "TransparentCutout")]}
    state["rtBlend0"] = deepcopy(state["rtBlend1"])
    state["stencilOp"] = deepcopy(state["stencilOpFront"])
    for key, value in dict(zTest=4, zWrite=1, culling=2, stencilReadMask=255, stencilWriteMask=255, stencilRef=0).items():
        state[key]["val"] = float(value)
    state["gpuProgramID"] = 31876
    shader["m_AssetGUID"] = {f"data[{i}]": n for i, n in enumerate((0x223ac15f, 0xf049468b, 0xbcff774a, 0x964a06be))}
    set_programs(shader, render_pass, binaries)
    obj.save_typetree(shader)

    index = next(o for o in file.objects.values() if o.type.name == "AssetBundle")
    manifest = index.read_typetree()
    reference = dict(m_FileID=0, m_PathID=obj.path_id)
    manifest.update(m_Name=TARGET.name, m_AssetBundleName=TARGET.name, m_PreloadTable=[reference],
                    m_Container=[(ASSET, dict(preloadIndex=0, preloadSize=1, asset=reference))])
    index.save_typetree(manifest)
    # Separate CAB identity allows simultaneous use with Player Outlines.
    file.objects = {obj.path_id: obj, index.path_id: index}
    file.name = "CAB-c893ae3063f94b1caca426ddc202cc76"
    file.parent.files = {file.name: file}
    return file.parent.save(packer="original")


def verify(bundle, binaries):
    env = UnityPy.load(bundle)
    assert list(env.container.keys()) == [ASSET]
    shader = env.container[ASSET].read_typetree()
    assert shader["m_ParsedForm"]["m_Name"] == "iiMenu/GorillaFur"
    render_pass = shader["m_ParsedForm"]["m_SubShaders"][0]["m_Passes"][0]
    raw = lz4.block.decompress(bytes(shader["compressedBlob"]), uncompressed_size=shader["decompressedLengths"][0][0])
    for vertex in (True, False):
        stage = render_pass["progVertex" if vertex else "progFragment"]
        for prog in stage["m_PlayerSubPrograms"][3]:
            offset, size, segment = struct.unpack_from("<III", raw, 4 + 12 * prog["m_BlobIndex"])
            assert segment == 0 and offset + size <= len(raw)
            assert binaries[vertex, 4 in prog["m_KeywordIndices"]] in raw[offset:offset + size]


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--dump", type=Path, help="also write raw DXBC for standalone GPU tests")
    variants = compile_variants(parser.parse_args().dump)
    bundle = package(variants)
    verify(bundle, variants)
    TARGET.write_bytes(bundle)
    print("Verified", TARGET, len(bundle), "bytes")
