"""Builds preview.html: the game's own ForestScene.cginc and forest.bytes running in WebGL."""
import base64, os
here = os.path.dirname(os.path.abspath(__file__)); res = os.path.join(here, "../../Assets/Resources/CyclingForest/")
core = open(res + "ForestScene.cginc").read()
data = base64.b64encode(open(res + "forest.bytes", "rb").read()).decode()
html = open(os.path.join(here, "preview.template.html")).read()
open(os.path.join(here, "preview.html"), "w").write(html.replace("/*CORE*/", core).replace("/*DATA*/", data))
