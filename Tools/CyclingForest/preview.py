"""Builds preview.html: the game's own shader, scenes, samples and tune running in a browser."""
import base64, glob, json, os
here = os.path.dirname(os.path.abspath(__file__)); res = os.path.join(here, "../../Assets/Resources/")
data = {os.path.splitext(os.path.basename(f))[0]: base64.b64encode(open(f, "rb").read()).decode()
        for f in glob.glob(res + "CyclingForest/*.bytes") + glob.glob(res + "Jazz/*.wav")}
data["tune"] = json.load(open(res + "Jazz/tune.json"))
html = open(os.path.join(here, "preview.template.html")).read()
html = html.replace("/*CORE*/", open(res + "CyclingForest/ForestScene.cginc").read()).replace("/*DATA*/", json.dumps(data))
open(os.path.join(here, "preview.html"), "w").write(html)
