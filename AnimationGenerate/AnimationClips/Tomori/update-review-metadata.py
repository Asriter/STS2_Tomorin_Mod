"""Record image inspection and hashes; never modify any image pixels."""
from pathlib import Path
import hashlib
import json
from PIL import Image

ROOT = Path(__file__).resolve().parent

def read(name):
    return json.loads((ROOT / name).read_text(encoding='utf-8-sig'))

def write(name, value):
    (ROOT / name).write_text(json.dumps(value, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')

def inspect(path):
    file = ROOT / path
    with Image.open(file) as im:
        alpha = im.getchannel('A')
        return {'path': path, 'sha256': hashlib.sha256(file.read_bytes()).hexdigest(),
                'width': im.width, 'height': im.height, 'mode': im.mode,
                'alpha_range': alpha.getextrema(),
                'alpha_ge_128_bbox': alpha.point(lambda p: 255 if p >= 128 else 0).getbbox(),
                'whole_bbox_is_not_a_body_scale_measurement': True}

outputs = read('generation-outputs-r01.json')
new_terminal = read('die/drafts/r02/generation.json')
extra = {'job': 8, 'action': 'die', 'pose': 'terminal', 'revision': 'r02',
         'source': new_terminal['source'], 'path': new_terminal['output']}
all_outputs = outputs + [extra]
measurements = [inspect('_shared/neutral-source.png')] + [inspect(o['path']) for o in all_outputs]
by_path = {m['path']: m for m in measurements}
manifest = read('keyframe-manifest-r01.json')
manifest['status'] = 'generated_pending_user_review'
manifest['generated_image_count'] = 9
manifest['unique_action_poses'] = 8
manifest['production_ready'] = False
manifest['video_input_ready'] = False
manifest['recommended_die_terminal'] = extra['path']
for pose in manifest['candidate_poses']:
    m = by_path[pose['planned_path']]
    pose.update({'status': 'generated_pending_user_review', 'sha256': m['sha256'],
                 'selected': False, 'image_dimensions': [m['width'], m['height']],
                 'generator': 'built-in image_gen', 'geometry_status': 'visual_review_only_not_input_approved'})
manifest['alternate_candidates'] = [{'action':'die','pose':'terminal','revision':'r02',
    'path':extra['path'],'sha256':by_path[extra['path']]['sha256'],
    'recommended_for_art_review':True,'selected':False,'status':'pending_user_review',
    'reason':'Limp arms and lowered microphone make defeat clearer than the curled r01 pose.'}]
write('keyframe-manifest-r01.json', manifest)

plan = read('animation-plan-v1.json')
plan['status'] = 'keyframes_ready_for_art_review'
plan['generation']['generated_image_count'] = 9
plan['generation']['generation_outputs'] = 'generation-outputs-r01.json; die/drafts/r02/generation.json'
plan['geometry']['standing_reference_measurement_status'] = 'image_dimensions_alpha_and_visual_inspection_complete'
plan['geometry']['cross_pose_measurement_status'] = 'visual_review_complete; calibrated_landmarks_and_ground_registration_pending'
plan['geometry']['video_input_ready'] = False
times = {('attack','peak'):0.55,('die','collapse'):0.55,('die','terminal'):0.90,
         ('idle_loop','breath'):1.0,('idle_loop','blink'):2.0,('cast','peak'):0.50,('hurt','peak'):0.10}
for action in plan['actions']:
    action['geometry_review_status'] = 'visual_review_only; production_registration_pending'
    for key in action['keyframes']:
        if (action['name'], key['id']) in times:
            key['time_seconds'] = times[(action['name'],key['id'])]
        if 'planned_path' in key:
            if action['name'] == 'die' and key['id'] == 'terminal':
                key['alternative_path'] = key['planned_path']
                key['planned_path'] = extra['path']
            m = by_path[key['planned_path']]
            key.update({'path':key['planned_path'],'sha256':m['sha256'],
                        'generation_status':'generated','selection_status':'pending_user_review',
                        'geometry_status':'not_production_approved'})
        if key['id'] == 'terminal_hold':
            key['status'] = 'candidate_available_pending_user_review'
    if action['name'] == 'idle_loop':
        action['blink_note'] = 'Blink should be brief around 2.0s, not held for the rest of the 4s cycle.'
    if action['name'] == 'hurt':
        action['motion_note'] = 'Add a short decisive backwards torso recoil in video; the static pose alone is restrained.'
plan['references'] += [
    {'url':'https://anime.bang-dream.com/mygo/character/tomori/','role':'official character identity'},
    {'url':'https://anime.bang-dream.com/avemujica/character/tomori/','role':'official vocalist/lyricist characterization'},
    {'url':'https://anime.bang-dream.com/mygo/story/','role':'official episodes 7, 10 and 11: stage anxiety and poetry'}]
plan['remaining_gates'] = ['user art approval','calibrated cross-pose geometry and ground registration',
    'transparent-edge cleanup check','verify current video provider/model/API limits before submission',
    'video and sprite production','Godot loading/playback validation','final acceptance before moving card to Over']
write('animation-plan-v1.json', plan)

qa = {'revision':'keyframes-r01-with-die-r02','status':'art_review_ready; video_input_gate_not_passed',
      'no_image_pixels_modified_locally':True,'files':measurements,
      'visual_checks': {'identity':'hair, eyes, outfit, boots and microphone preserved',
          'framing':'all intended anatomy and props visible in generated candidates',
          'action_readability':'attack/cast distinct; die r02 preferred; hurt needs quick motion',
          'geometry':'same canvas verified; same body scale is not inferred from canvas or silhouette bbox',
          'ground':'die contact points require calibrated registration before video',
          'alpha_edges':'true alpha verified; minor colored edge pixels need light/dark-background cleanup review'},
      'reference_observations': [
          {'source':'https://prts.wiki/w/三角初华','observed':'Spine front model; Idle 120 frames/4s, Skill_2_Loop 40 frames/1.33s; sampled midpoint. Musical performance posture and begin/loop/end structure.'},
          {'source':'https://prts.wiki/w/丰川祥子','observed':'Spine front model; Idle 120 frames/4s, Attack 39 frames/1.30s; sampled frame18/0.60s. Grounded keyboard performance and hand/torso articulation.'}],
      'approval':{'user_art':'pending','video_submitted':False,'sprite_exported':False,'godot_validated':False}}
write('geometry-review-r01.json',qa)
assert len(measurements) == 10
assert all(m['mode']=='RGBA' and (m['width'],m['height'])==(1254,1254) for m in measurements)
assert all(m['alpha_range']==(0,255) for m in measurements)
assert all((ROOT / x['path']).is_file() for x in all_outputs)
print(json.dumps({'generated_images':9,'unique_action_poses':8,'image_dimensions':'1254x1254 RGBA',
                  'pending':'user art approval and production geometry'}, ensure_ascii=False))
