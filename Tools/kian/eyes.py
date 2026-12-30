"""Six pairs of eyes for the same face, to choose from."""
import sys; import os; HERE = os.path.dirname(os.path.abspath(__file__)); WORK = os.environ.get('KIAN_WORK', os.path.join(HERE, 'work')); os.makedirs(WORK, exist_ok=True); sys.path[:0] = [HERE, os.path.dirname(HERE)]
import bpy, head, recipe, kian as K
E='eyes/@-eye-'; B='eyebrows/eyebrows-'
BASE=dict(recipe.KIAN)
# Tilt, upper lid, lower lid (mm, nose to temple), brows, how far the brow bone comes forward.
V={
 1:((5.,(-1.2,-.8,-.5,-.1,.3),(.0,.5,.9,1.0,.8)),(.0100,.0108,.0030,.0052),.45),      # hunter
 2:((7.,(-1.4,-.2,.6,.5,.2),(-.3,.0,.3,.7,.8)),(.0104,.0112,.0030,.0052),.45),       # hawk: wide open, gripping
 3:((6.,(-1.2,-1.4,-1.4,-1.0,-.2),(.2,1.0,1.4,1.4,1.0)),(.0092,.0104,.0022,.0050),.50),  # blade: long and narrow
 4:((3.,(-.6,-.1,.1,.1,.0),(.3,1.2,1.7,1.5,.9)),(.0100,.0092,.0024,.0054),.50),      # piercing: the lower lid is up
 5:((9.,(-2.0,-1.3,-.4,.4,.7),(.0,.3,.5,.7,.7)),(.0080,.0135,.0036,.0056),.55),      # wolf: a V from the nose
 6:((2.,(-.8,-.9,-.7,-.6,-.4),(.2,.6,.8,.7,.5)),(.0094,.0074,.0014,.0054),.60),      # cold: level, under a straight brow
}
if __name__=='__main__':
    for k in (int(a) for a in (sys.argv[1:] or '123456')):
        head.LIDS,head.BROW,fwd=V[k]; head.KIAN.clear(); head.KIAN.update({**BASE,B+'trans-forward':fwd}); head.GAZE=(.10,-1,-.02)
        bpy.ops.wm.read_factory_settings(use_empty=True); p,vt,g,eye,o=head.build(9000); K.stage(eye)
        L=bpy.data.lights.new('Light','AREA'); L.energy,L.size,L.color=5,.16,(1,.95,.88); q=bpy.data.objects.new('Light',L); q.location=(-.45,-1.5,eye[2]+.42); from mathutils import Vector; q.rotation_euler=(Vector((0,-.1,eye[2]))-q.location).to_track_quat('-Z','Y').to_euler(); bpy.context.collection.objects.link(q)     # The glint.
        K.shoot(os.path.join(WORK, f'eye{k}.png'),(.0,-.12,eye[2]+.006),1.15,7,(860,420),230,22,.0,8.)
