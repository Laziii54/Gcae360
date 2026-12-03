// carview-next — 3D scene.
//
// A car built from parts.json anchors: a neutral body shell, one mesh per part,
// a studio environment generated at runtime (no HDR file, no network), soft
// shadows and a contact shadow. The page decides *which* parts matter; this
// module only knows how to show, dim, fly to and switch vehicle layouts.
import * as THREE from 'three';
import { OrbitControls } from 'three/addons/controls/OrbitControls.js';
import { RoundedBoxGeometry } from 'three/addons/geometries/RoundedBoxGeometry.js';
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';

export const SYSTEM_COLORS = {
  engine: 0xef7d3c, fuel: 0xf2c14e, intake: 0x8bd3dd, ignition: 0xffd166,
  emissions: 0x9aa5b1, cooling: 0x4cc9f0, transmission: 0xb388ff, drivetrain: 0x7dd3fc,
  brakes: 0xf87171, suspension: 0xa3e635, electrical: 0x60a5fa, hvac: 0x5eead4,
  body: 0x8b95a5, hybrid: 0xfb923c, safety: 0xf472b6
};

const PART_SIZE = {
  engine_block: [62, 54, 82], cylinder_head: [64, 18, 76], valve_cover: [56, 12, 66],
  oil_pan: [54, 10, 70], gearbox: [44, 38, 62], hv_battery_pack: [130, 16, 170],
  fuel_tank: [110, 26, 92], radiator: [92, 52, 10], catalytic_converter: [46, 20, 60],
  dpf: [58, 20, 62], scr_catalyst: [50, 20, 58], adblue_tank: [46, 36, 46],
  intercooler: [70, 26, 14], inverter: [40, 26, 34], electric_motor: [46, 40, 46],
  dcdc_converter: [26, 18, 30], charging_module: [28, 20, 30], battery: [34, 22, 24],
  air_filter: [38, 24, 30], maf_sensor: [10, 10, 14], throttle_body: [18, 14, 16],
  intake_manifold: [52, 14, 22], fuel_rail: [40, 8, 10], fuel_injectors: [36, 8, 10],
  turbocharger: [24, 22, 24], exhaust_manifold: [40, 12, 26], muffler: [50, 16, 70],
  driveshaft: [8, 8, 180], differential_rear: [30, 26, 26], transfer_case: [26, 26, 30],
  brake_caliper_fl: [14, 22, 26], brake_caliper_fr: [14, 22, 26],
  brake_caliper_rl: [14, 20, 24], brake_caliper_rr: [14, 20, 24],
  brake_disc_fl: [10, 44, 44], abs_module: [22, 16, 18], brake_master_cylinder: [16, 16, 26],
  srs_module: [20, 14, 18], airbag_driver: [30, 14, 18], airbag_passenger: [34, 14, 18],
  wiring_harness_engine: [10, 6, 90], wiring_harness_body: [8, 6, 200], can_bus: [6, 6, 240],
  hv_cables: [8, 8, 120], charge_port: [16, 16, 10], ecm: [20, 14, 16], bcm: [20, 14, 14],
  fuse_box_engine: [18, 14, 14], fuse_box_cabin: [16, 12, 12], starter: [16, 14, 20],
  alternator: [18, 18, 18], water_pump: [14, 14, 14], thermostat: [10, 10, 10],
  coolant_reservoir: [18, 20, 14], cooling_fan: [12, 40, 40], ac_compressor: [18, 18, 18],
  ac_condenser: [60, 30, 8], evaporator: [26, 20, 14], blower_motor: [18, 18, 18],
  steering_rack: [140, 10, 12], power_steering_pump: [16, 16, 16],
  front_strut_left: [12, 60, 12], front_strut_right: [12, 60, 12],
  rear_shock_left: [12, 56, 12], rear_shock_right: [12, 56, 12],
  fuel_pump: [14, 16, 14], fuel_filter: [12, 18, 12], evap_canister: [22, 14, 16],
  fuel_pressure_regulator: [10, 10, 10], high_pressure_pump: [18, 18, 18],
  timing_belt: [8, 40, 40], glow_plugs: [24, 6, 6], spark_plugs: [18, 6, 6],
  ignition_coils: [26, 12, 8], ignition_module: [18, 12, 12], o2_sensor_upstream: [8, 8, 16],
  o2_sensor_downstream: [8, 8, 16], nox_sensor: [8, 8, 14], egr_valve: [14, 14, 14],
  egr_cooler: [18, 16, 30], pcv_valve: [8, 8, 8], valve_body: [30, 14, 22],
  torque_converter: [26, 26, 20], clutch: [26, 26, 14], transmission_oil_pan: [40, 10, 46],
  tcm: [16, 12, 12], cv_axle_left: [10, 10, 90], cv_axle_right: [10, 10, 90],
  bms: [24, 10, 30], srs_module: [20, 14, 18], seatbelt_tensioner: [12, 30, 12]
};

const BODY = {
  sedan: { length: 430, width: 180, lower: 58, cabin: 52, cabinZ: -8, wheelR: 31 },
  suv: { length: 448, width: 188, lower: 74, cabin: 62, cabinZ: -14, wheelR: 36 },
  hatchback: { length: 398, width: 176, lower: 56, cabin: 56, cabinZ: -18, wheelR: 30 },
  wagon: { length: 452, width: 180, lower: 58, cabin: 54, cabinZ: -20, wheelR: 31 }
};

export function createViewer(canvas) {
  const renderer = new THREE.WebGLRenderer({ canvas, antialias: true, powerPreference: 'high-performance' });
  renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));
  renderer.shadowMap.enabled = true;
  renderer.shadowMap.type = THREE.PCFSoftShadowMap;
  renderer.toneMapping = THREE.ACESFilmicToneMapping;
  renderer.toneMappingExposure = 1.1;
  renderer.outputColorSpace = THREE.SRGBColorSpace;

  const scene = new THREE.Scene();
  scene.background = new THREE.Color(0x070a0e);
  scene.fog = new THREE.Fog(0x070a0e, 900, 1900);

  const camera = new THREE.PerspectiveCamera(32, 1, 1, 5000);
  camera.position.set(640, 330, 640);

  const controls = new OrbitControls(camera, canvas);
  controls.enableDamping = true;
  controls.dampingFactor = 0.08;
  controls.minDistance = 220;
  controls.maxDistance = 1300;
  controls.maxPolarAngle = Math.PI * 0.62;
  controls.target.set(0, 60, 0);

  // ---- studio environment: softboxes rendered into a PMREM -----------------
  scene.environment = buildStudioEnvironment(renderer);

  const key = new THREE.DirectionalLight(0xffffff, 2.4);
  key.position.set(320, 520, 380);
  key.castShadow = true;
  key.shadow.mapSize.set(2048, 2048);
  key.shadow.camera.near = 100;
  key.shadow.camera.far = 1600;
  key.shadow.camera.left = -420;
  key.shadow.camera.right = 420;
  key.shadow.camera.top = 420;
  key.shadow.camera.bottom = -420;
  key.shadow.bias = -0.0006;
  key.shadow.radius = 3;
  scene.add(key);

  const fill = new THREE.HemisphereLight(0x9fb6d4, 0x0b0d10, 0.55);
  scene.add(fill);

  const rim = new THREE.DirectionalLight(0x6ea8ff, 1.1);
  rim.position.set(-420, 260, -520);
  scene.add(rim);

  // ---- floor + contact shadow ---------------------------------------------
  const floor = new THREE.Mesh(
    new THREE.CircleGeometry(1400, 64),
    new THREE.MeshStandardMaterial({ color: 0x0b0f14, roughness: 0.55, metalness: 0.25 })
  );
  floor.rotation.x = -Math.PI / 2;
  floor.receiveShadow = true;
  scene.add(floor);

  const contact = new THREE.Mesh(
    new THREE.PlaneGeometry(520, 980),
    new THREE.MeshBasicMaterial({ map: contactShadowTexture(), transparent: true, depthWrite: false, opacity: 0.85 })
  );
  contact.rotation.x = -Math.PI / 2;
  contact.position.y = 1.2;
  scene.add(contact);

  // ---- car ----------------------------------------------------------------
  const carGroup = new THREE.Group();
  scene.add(carGroup);

  const bodyGroup = new THREE.Group();
  carGroup.add(bodyGroup);

  // A real licensed shell (Sloyd/TopoSphere sedan, CC BY 4.0) replaces the
  // procedural body as soon as it loads; the boxes stay as a fast fallback.
  const shellGroup = new THREE.Group();
  bodyGroup.add(shellGroup);
  let shellLoaded = false;

  // One licensed shell per body type. The sedan is the realistic Sloyd asset;
  // the others are CC0 Quaternius models, normalised to the same 430 length.
  const SHELLS = {
    sedan: { url: 'models/sedan.glb', rotateY: 0 },
    suv: { url: 'models/suv.glb', rotateY: Math.PI / 2 },
    hatchback: { url: 'models/hatchback.glb', rotateY: Math.PI / 2 },
    wagon: { url: 'models/wagon.glb', rotateY: Math.PI / 2 }
  };
  const shellCache = new Map();
  let activeShell = null;
  // The last body the user asked for: an in-flight load that finishes later
  // must not replace a newer choice (sedan finishing after an SUV click).
  let requestedShell = null;

  const partsGroup = new THREE.Group();
  carGroup.add(partsGroup);

  const paint = new THREE.MeshPhysicalMaterial({
    color: 0x4a6285, metalness: 0.45, roughness: 0.35, clearcoat: 0.8, clearcoatRoughness: 0.14
  });
  const glass = new THREE.MeshPhysicalMaterial({
    color: 0x0a1118, metalness: 0.1, roughness: 0.06, transparent: true, opacity: 0.72
  });
  const rubber = new THREE.MeshStandardMaterial({ color: 0x0c0d10, roughness: 0.95 });
  const rimMat = new THREE.MeshStandardMaterial({ color: 0x9aa4b2, metalness: 0.95, roughness: 0.25 });
  const chrome = new THREE.MeshStandardMaterial({ color: 0xdfe6ee, metalness: 1, roughness: 0.14 });

  const bodyParts = [];
  let shape = BODY.sedan;

  /**
   * The body is an extruded side profile (hood, windshield, roof, trunk), not a
   * stack of boxes: that single change is what makes the silhouette read as a
   * car from any camera angle.
   */
  function normalizeShell(root, rotateY) {
    // The parts are authored in car space (length on Z, engine at +Z). The GLB
    // shells come with different axes, so after the nominal rotation we measure
    // the result and turn it another 90° if its length still lies on X — that is
    // what made the hatchback stand sideways while the parts stayed lengthwise.
    root.rotation.y = rotateY;
    root.updateMatrixWorld(true);

    const initialBox = new THREE.Box3().setFromObject(root);
    const initialSize = new THREE.Vector3();
    initialBox.getSize(initialSize);
    if (initialSize.x > initialSize.z) {
      root.rotation.y += Math.PI / 2;
      root.updateMatrixWorld(true);
    }

    const box = new THREE.Box3().setFromObject(root);
    const size = new THREE.Vector3();
    box.getSize(size);
    const longest = Math.max(size.x, size.z);
    const scale = longest > 0 ? 430 / longest : 1;
    root.scale.setScalar(scale);
    root.updateMatrixWorld(true);

    const box2 = new THREE.Box3().setFromObject(root);
    const center = new THREE.Vector3();
    box2.getCenter(center);
    root.position.x -= center.x;
    root.position.z -= center.z;
    root.position.y -= box2.min.y;

    root.traverse((node) => {
      if (!node.isMesh) return;
      node.castShadow = true;
      node.receiveShadow = true;
    });

    return root;
  }

  function showShell(key) {
    requestedShell = key;
    if (activeShell === key) return;
    const def = SHELLS[key];
    if (!def) return;

    if (shellCache.has(key)) {
      for (const [id, group] of shellCache) group.visible = id === key;
      activeShell = key;
      shellLoaded = true;
      for (const mesh of bodyParts) mesh.visible = false;
      applyMode();
      return;
    }

    const loader = new GLTFLoader();
    loader.load(
      def.url,
      (gltf) => {
        const root = normalizeShell(gltf.scene, def.rotateY);
        shellCache.set(key, root);
        shellGroup.add(root);

        if (requestedShell !== key) {
          root.visible = false;
          return;
        }

        for (const [id, group] of shellCache) group.visible = id === key;
        activeShell = key;
        shellLoaded = true;
        for (const mesh of bodyParts) mesh.visible = false;
        applyMode();
      },
      undefined,
      (error) => console.warn('[carview] shell model failed to load', def.url, error)
    );
  }

  function buildBody(spec) {
    for (const mesh of bodyParts.splice(0)) {
      mesh.geometry.dispose();
      mesh.removeFromParent();
    }

    const L = spec.length;
    const W = spec.width;
    const belt = 20 + spec.lower;          // top of the doors / bottom of the glass
    const roof = belt + spec.cabin;
    const zRear = -L / 2;
    const zFront = L / 2;

    const wheelZ = L / 2 - 82;
    const archR = spec.wheelR + 6;

    const profile = new THREE.Shape();
    profile.moveTo(zRear, 30);
    profile.lineTo(zRear + 6, 62);
    profile.lineTo(zRear + L * 0.06, belt - 6);
    profile.lineTo(-L * 0.30, belt + 4);          // rear deck
    profile.lineTo(-L * 0.22, belt + 6);
    profile.lineTo(-L * 0.11, roof - 6);          // rear glass
    profile.lineTo(L * 0.03, roof);
    profile.lineTo(L * 0.15, roof - 2);           // roof
    profile.lineTo(L * 0.26, belt + 8);           // windshield
    profile.lineTo(L * 0.34, belt + 2);
    profile.lineTo(L * 0.46, belt - 4);           // hood
    profile.lineTo(zFront - 4, belt - 14);
    profile.lineTo(zFront, 54);
    profile.lineTo(zFront, 30);
    // Bottom edge, cut by two wheel arches (front, then rear).
    profile.lineTo(wheelZ + archR, 30);
    profile.absarc(wheelZ, 30, archR, 0, Math.PI, false);
    profile.lineTo(-wheelZ + archR, 30);
    profile.absarc(-wheelZ, 30, archR, 0, Math.PI, false);
    profile.lineTo(zRear, 30);

    const shellGeometry = new THREE.ExtrudeGeometry(profile, {
      depth: W, bevelEnabled: true, bevelThickness: 5, bevelSize: 5, bevelSegments: 3, curveSegments: 6
    });
    shellGeometry.translate(0, 0, -W / 2);
    shellGeometry.rotateY(-Math.PI / 2);

    const shell = new THREE.Mesh(shellGeometry, paint);
    shell.userData.isShell = true;

    // Glasshouse: two side windows per side, just proud of the paint surface.
    const glassParts = [];
    const windowShape = (z0, z1) => {
      const s = new THREE.Shape();
      s.moveTo(z0, belt + 4);
      s.lineTo(z0 + 18, roof - 8);
      s.lineTo(z1 - 12, roof - 8);
      s.lineTo(z1, belt + 4);
      s.lineTo(z0, belt + 4);
      return s;
    };
    for (const side of [-1, 1]) {
      for (const [zc, len] of [[-L * 0.11, L * 0.15], [L * 0.07, L * 0.17]]) {
        const mesh = new THREE.Mesh(new THREE.BoxGeometry(2, spec.cabin * 0.5, len), glass);
        mesh.position.set(side * (W / 2 + 6.5), belt + spec.cabin * 0.5, zc);
        glassParts.push(mesh);
      }
    }

    // Windshield and rear glass follow the profile slope exactly.
    const glassPanel = (p1, p2, width) => {
      const a = new THREE.Vector3(...p1);
      const b = new THREE.Vector3(...p2);
      const dir = b.clone().sub(a);
      const len = dir.length();
      dir.normalize();
      const mesh = new THREE.Mesh(new THREE.BoxGeometry(width, 3, len), glass);
      mesh.position.copy(a).add(b).multiplyScalar(0.5);
      mesh.quaternion.setFromUnitVectors(new THREE.Vector3(0, 0, 1), dir);
      return mesh;
    };
    const windshield = glassPanel([0, belt + 8, L * 0.26], [0, roof - 2, L * 0.15], W - 38);
    const rearGlass = glassPanel([0, belt + 6, -L * 0.22], [0, roof - 6, -L * 0.11], W - 44);

    const wheels = [];
    for (const [x, z] of [[-1, 1], [1, 1], [-1, -1], [1, -1]]) {
      const tyre = new THREE.Mesh(new THREE.CylinderGeometry(spec.wheelR, spec.wheelR, 26, 30), rubber);
      tyre.rotation.z = Math.PI / 2;
      tyre.position.set(x * (W / 2 - 16), spec.wheelR, z * wheelZ);
      const disc = new THREE.Mesh(new THREE.CylinderGeometry(spec.wheelR * 0.62, spec.wheelR * 0.62, 34, 24), rimMat);
      disc.rotation.z = Math.PI / 2;
      disc.position.copy(tyre.position);

      const hub = new THREE.Mesh(new THREE.CylinderGeometry(spec.wheelR * 0.18, spec.wheelR * 0.18, 36, 12),
        new THREE.MeshStandardMaterial({ color: 0x2a3038, metalness: 0.8, roughness: 0.4 }));
      hub.rotation.z = Math.PI / 2;
      hub.position.copy(tyre.position);

      wheels.push(tyre, disc, hub);
    }

    const grille = new THREE.Mesh(new THREE.BoxGeometry(W - 56, 12, 5), chrome);
    grille.position.set(0, 52, zFront + 1);
    const headL = new THREE.Mesh(new THREE.BoxGeometry(36, 10, 5), chrome);
    headL.position.set(-(W / 2 - 36), 60, zFront - 2);
    const headR = headL.clone();
    headR.position.x = W / 2 - 36;
    const tailL = new THREE.Mesh(new THREE.BoxGeometry(34, 9, 4), new THREE.MeshStandardMaterial({ color: 0x7f1d1d, emissive: 0x330808 }));
    tailL.position.set(-(W / 2 - 34), 66, zRear + 2);
    const tailR = tailL.clone();
    tailR.position.x = W / 2 - 34;

    // Bumpers, mirrors and door seams: the small details that make the
    // silhouette read as a car instead of a solid extrusion.
    const bumperMat = new THREE.MeshStandardMaterial({ color: 0x14181e, roughness: 0.72, metalness: 0.2 });
    const frontBumper = new THREE.Mesh(new THREE.BoxGeometry(W + 2, 16, 26), bumperMat);
    frontBumper.position.set(0, 38, zFront - 4);
    const rearBumper = new THREE.Mesh(new THREE.BoxGeometry(W + 2, 16, 24), bumperMat);
    rearBumper.position.set(0, 38, zRear + 4);

    const mirrorL = new THREE.Mesh(new THREE.BoxGeometry(10, 8, 16), paint);
    mirrorL.position.set(-(W / 2 + 9), belt + 4, L * 0.20);
    const mirrorR = mirrorL.clone();
    mirrorR.position.x = W / 2 + 8;

    const seams = [];
    for (const side of [-1, 1]) {
      for (const z of [-L * 0.14, L * 0.06, L * 0.22]) {
        const seam = new THREE.Mesh(new THREE.BoxGeometry(0.8, spec.cabin * 0.9, 2), bumperMat);
        seam.position.set(side * (W / 2 + 6.2), belt + spec.cabin * 0.35, z);
        seams.push(seam);
      }
    }

    bodyParts.push(
      shell, ...glassParts, windshield, rearGlass, grille, headL, headR, tailL, tailR,
      frontBumper, rearBumper, mirrorL, mirrorR, ...seams, ...wheels
    );
    for (const mesh of bodyParts) {
      mesh.castShadow = true;
      mesh.receiveShadow = true;
      mesh.visible = !shellLoaded;
      bodyGroup.add(mesh);
    }

    state.dims = { belt, roof, L, W };
  }

  // ---- parts --------------------------------------------------------------
  const partMeshes = new Map();

  // Shape classes: a DPF is a canister, a radiator a thin plate, a battery pack
  // a slab, a harness a tube. Boxes for everything made the anatomy unreadable.
  const CYLINDERS = new Set([
    'dpf', 'scr_catalyst', 'catalytic_converter', 'muffler', 'fuel_filter', 'air_filter',
    'evap_canister', 'torque_converter', 'ac_compressor', 'alternator', 'starter', 'water_pump',
    'fuel_pump', 'charcoal_canister'
  ]);
  const TUBES = new Set([
    'wiring_harness_engine', 'wiring_harness_body', 'can_bus', 'hv_cables', 'driveshaft',
    'cv_axle_left', 'cv_axle_right', 'fuel_rail', 'steering_rack', 'coolant_hoses'
  ]);

  function partGeometry(part) {
    const size = PART_SIZE[part.id] || defaultSize(part.system);
    const [sx, sy, sz] = size.map((value) => Math.max(value, 11));

    if (TUBES.has(part.id)) {
      const geo = new THREE.CylinderGeometry(Math.max(3, Math.min(sx, sy) / 2), Math.max(3, Math.min(sx, sy) / 2), sz, 12);
      geo.rotateX(Math.PI / 2); // long axis along Z
      return geo;
    }

    if (CYLINDERS.has(part.id)) {
      const radius = Math.max(5, Math.min(sx, sy) / 2);
      const geo = new THREE.CylinderGeometry(radius, radius, Math.max(sz, 12), 20);
      geo.rotateX(Math.PI / 2);
      return geo;
    }

    return new RoundedBoxGeometry(sx, sy, sz, 2, Math.min(4, Math.min(sx, sy, sz) / 3));
  }

  function defaultSize(system) {
    switch (system) {
      case 'electrical': return [16, 12, 14];
      case 'hybrid': return [34, 16, 34];
      case 'brakes': return [16, 16, 16];
      case 'suspension': return [12, 40, 12];
      case 'body': return [40, 30, 20];
      default: return [20, 18, 20];
    }
  }

  function buildParts(parts) {
    for (const [id, mesh] of partMeshes) {
      mesh.geometry.dispose();
      mesh.removeFromParent();
      partMeshes.delete(id);
    }

    for (const part of parts) {
      const material = new THREE.MeshStandardMaterial({
        color: SYSTEM_COLORS[part.system] || 0x9aa5b1,
        metalness: 0.35,
        roughness: 0.45,
        emissive: 0x000000
      });
      const mesh = new THREE.Mesh(partGeometry(part), material);
      mesh.position.fromArray(part.anchor);
      mesh.userData.partId = part.id;
      mesh.userData.system = part.system;
      mesh.userData.anchor = new THREE.Vector3().fromArray(part.anchor);
      mesh.userData.explode = new THREE.Vector3().fromArray(part.explode || [0, 20, 0]);
      mesh.castShadow = true;
      mesh.visible = false;
      partsGroup.add(mesh);
      partMeshes.set(part.id, mesh);
    }
  }

  // ---- state --------------------------------------------------------------
  const state = {
    mode: 'normal',
    fuel: 'petrol',
    body: 'sedan',
    highlighted: [],
    labels: [],
    partsById: new Map()
  };

  let tween = null;

  // ---- schematic style -----------------------------------------------------
  // A technical drawing reads better than half-realistic boxes: one flat body
  // colour, a thin outline, a grid floor, and numbers on the car instead of
  // floating text that covers it.
  let style = 'real';
  const schematicPaint = new THREE.MeshStandardMaterial({
    color: 0x223549, roughness: 0.92, metalness: 0.04, flatShading: true
  });
  const schematicLine = new THREE.LineBasicMaterial({ color: 0x5f92c0, transparent: true, opacity: 0.45 });
  let schematicGrid = null;

  function applyStyle() {
    const schematic = style === 'schematic';

    for (const [key, group] of shellCache) {
      group.visible = !schematic && key === activeShell;
    }

    for (const mesh of bodyParts) {
      mesh.visible = schematic ? true : !shellLoaded;

      if (schematic) {
        if (!mesh.userData.realMaterial) mesh.userData.realMaterial = mesh.material;
        mesh.material = schematicPaint;
        if (!mesh.userData.edges && mesh.userData.isShell) {
          const edges = new THREE.LineSegments(new THREE.EdgesGeometry(mesh.geometry, 42), schematicLine);
          edges.renderOrder = 1;
          mesh.add(edges);
          mesh.userData.edges = edges;
        }
      } else if (mesh.userData.realMaterial) {
        mesh.material = mesh.userData.realMaterial;
      }
    }

    if (schematic && !schematicGrid) {
      schematicGrid = new THREE.GridHelper(1500, 30, 0x2c4f6e, 0x15212d);
      schematicGrid.position.y = 0.4;
      scene.add(schematicGrid);
    } else if (!schematic && schematicGrid) {
      scene.remove(schematicGrid);
      schematicGrid.geometry.dispose();
      schematicGrid = null;
    }

    camera.fov = schematic ? 30 : 32;
    camera.updateProjectionMatrix();

    if (schematic) {
      const dir = camera.position.clone().sub(controls.target).normalize();
      camera.position.copy(controls.target).add(dir.multiplyScalar(1350));
      controls.update();
    }
  }

  function setStyle(next) {
    style = next === 'schematic' ? 'schematic' : 'real';
    applyStyle();
    applyMode();
    lastLabelKey = '';
  }

  function setVehicle(fuel, bodyKey) {
    state.fuel = fuel;
    state.body = bodyKey in BODY ? bodyKey : 'sedan';
    shape = BODY[state.body];
    buildBody(shape);
    applyPartVariants();
    showShell(state.body);
    applyMode();
  }

  function applyPartVariants() {
    const dims = state.dims || { belt: 78, W: 180 };
    const engineBay = ['engine', 'fuel', 'intake', 'ignition', 'emissions', 'cooling', 'electrical'];

    for (const mesh of partMeshes.values()) {
      const part = state.partsById.get(mesh.userData.partId);
      if (!part) continue;
      const variant = part.variants && part.variants[state.fuel];
      const anchor = variant || part.anchor;
      let [x, y, z] = anchor;

      // The anchors were authored against a taller engine bay; clamp them to
      // this body so a part never floats on top of the hood.
      if (engineBay.includes(part.system) && z > 70) y = Math.min(y, dims.belt + 4);
      x = Math.max(-dims.W / 2 + 8, Math.min(dims.W / 2 - 8, x));

      mesh.userData.anchor.set(x, y, z);
    }
  }

  function setData(partsDoc) {
    state.partsDoc = partsDoc;
    state.partsById = new Map(partsDoc.parts.map((p) => [p.id, p]));
    buildParts(partsDoc.parts.filter((p) => applies(p, state.fuel)));
  }

  function applies(part, fuel) {
    if (!part.fx || part.fx.length === 0) return true;
    if (part.fx.includes(fuel)) return true;
    // A hybrid code on a petrol car still needs the engine-side parts.
    if (fuel === 'hybrid' && part.fx.includes('phev')) return true;
    return false;
  }

  function rebuildParts() {
    const parts = state.partsDoc.parts.filter((p) => applies(p, state.fuel));
    buildParts(parts);
    applyPartVariants();
    applyMode();
    highlight(state.highlighted);
  }

  function setMode(mode) {
    state.mode = mode;
    applyMode();
  }

  function applyMode() {
    // Style first: it swaps the body materials, and the ghosting pass below has
    // to see the materials that are actually on screen.
    applyStyle();
    const xray = state.mode === 'xray';
    const exploded = state.mode === 'exploded';
    const dim = 0.18;

    bodyGroup.traverse((o) => {
      if (!o.isMesh) return;
      const ghost = !xray && state.highlighted.length > 0;
      // A GLB shell may use material arrays; every material must be ghosted.
      const materials = Array.isArray(o.material) ? o.material : [o.material];
      for (const material of materials) {
        material.transparent = xray || ghost;
        material.opacity = xray ? 0.16 : ghost ? 0.18 : 1;
        material.depthWrite = !(xray || ghost);
      }
      o.renderOrder = ghost || xray ? -1 : 0;
      o.castShadow = !xray;
    });

    const focused = state.highlighted.length > 0;
    for (const mesh of partMeshes.values()) {
      const isTarget = mesh.userData.highlighted === true;

      // Focus view: every part stays on screen but almost transparent, so the
      // driver sees the whole car and the faulty part in red — nothing else
      // competes for attention.
      mesh.visible = xray || isTarget;
      mesh.material.transparent = !isTarget;
      mesh.material.opacity = isTarget ? 1 : (focused ? 0.08 : 1);
      mesh.material.depthWrite = isTarget;
      mesh.material.color.setHex(isTarget ? 0xff3b30 : 0x7d93a8);
      mesh.material.emissive.setHex(isTarget ? 0xff2a1a : 0x000000);
      mesh.material.emissiveIntensity = isTarget ? 1.3 : 0;

      if (exploded && isTarget) {
        mesh.position.copy(mesh.userData.anchor).add(mesh.userData.explode);
      } else {
        mesh.position.copy(mesh.userData.anchor);
      }
    }
  }

  const markerGeo = new THREE.SphereGeometry(6, 16, 12);
  const markers = [0, 1, 2].map(() => {
    const material = new THREE.MeshBasicMaterial({
      color: 0x62b0ff, transparent: true, opacity: 0.95, depthTest: false
    });
    const mesh = new THREE.Mesh(markerGeo, material);
    mesh.renderOrder = 40;
    mesh.visible = false;
    scene.add(mesh);
    return mesh;
  });

  function updateMarkers(ids) {
    markers.forEach((marker, index) => {
      const mesh = partMeshes.get(ids[index]);
      if (!mesh) {
        marker.visible = false;
        return;
      }
      marker.position.copy(mesh.userData.anchor);
      marker.visible = style !== 'schematic';
      marker.material.color.setHex(index === 0 ? 0xff3b30 : 0xd9342a);
      marker.scale.setScalar(index === 0 ? 1.25 : 0.9);
    });
  }

  const linkGeometry = new THREE.BufferGeometry();
  const linkMaterial = new THREE.LineDashedMaterial({ color: 0x4f9dff, dashSize: 8, gapSize: 6, transparent: true, opacity: 0.85 });
  const links = new THREE.Line(linkGeometry, linkMaterial);
  links.visible = false;
  scene.add(links);

  function updateLinks(ids) {
    const primary = partMeshes.get(ids[0]);
    const others = ids.slice(1).map((id) => partMeshes.get(id)).filter(Boolean);
    if (!primary || others.length === 0) {
      links.visible = false;
      return;
    }
    const points = [];
    for (const mesh of others) {
      points.push(primary.userData.anchor.clone(), mesh.userData.anchor.clone());
    }
    linkGeometry.setFromPoints(points);
    links.computeLineDistances();
    links.visible = true;
  }

  function highlight(ids) {
    state.highlighted = ids.slice();
    for (const mesh of partMeshes.values()) {
      mesh.userData.highlighted = false;
      mesh.material.emissive.setHex(0x000000);
      mesh.material.emissiveIntensity = 1;
      mesh.material.depthTest = true;
      mesh.renderOrder = 0;
      mesh.scale.setScalar(1);
    }

    ids.forEach((id, index) => {
      const mesh = partMeshes.get(id);
      if (!mesh) return;
      mesh.userData.highlighted = true;
      mesh.material.emissive.setHex(index === 0 ? 0x3b8bff : 0x1d4f9a);
      mesh.material.emissiveIntensity = (index === 0 ? 1.15 : 0.6) * (style === 'schematic' ? 2.2 : 1);
      mesh.material.depthTest = false;
      mesh.renderOrder = 10 + (ids.length - index);
      mesh.scale.setScalar(index === 0 ? 2.3 : 1.7);
    });

    applyMode();
    updateLinks(ids);
    updateMarkers(ids);
    if (ids.length) flyTo(ids[0]);
  }

  /** Shows one system's parts in x-ray and flies to the first one. */
  function highlightSystem(system) {
    if (!state.partsDoc) return;
    const ids = state.partsDoc.parts
      .filter((part) => part.system === system && partMeshes.has(part.id))
      .slice(0, 3)
      .map((part) => part.id);
    if (!ids.length) return;
    setMode('xray');
    highlight(ids);
  }

  function flyTo(id) {
    const mesh = partMeshes.get(id);
    if (!mesh) return;
    // Always frame the whole car from the quarter the part sits in: the marker
    // shows the exact spot, the body keeps the context.
    const anchor = mesh.userData.anchor;
    const sideSign = anchor.x >= 0 ? 1 : -1;
    const depthSign = anchor.z >= 0 ? 1 : -1;
    const lookAt = new THREE.Vector3(0, 65, 0);
    const offset = new THREE.Vector3(sideSign * 560, 300, depthSign * 460);

    tween = {
      from: { pos: camera.position.clone(), target: controls.target.clone() },
      to: { pos: lookAt.clone().add(offset), target: lookAt },
      start: performance.now(),
      duration: 750
    };
  }

  function preset(name) {
    const positions = {
      reset: [560, 300, 600],
      front: [0, 190, 900],
      rear: [0, 200, -900],
      left: [-900, 190, 0],
      right: [900, 190, 0],
      top: [0, 1000, 10],
      under: [0, -320, 560],
      engine: [300, 220, 520]
    };
    const p = positions[name] || positions.reset;
    tween = {
      from: { pos: camera.position.clone(), target: controls.target.clone() },
      to: { pos: new THREE.Vector3(...p), target: new THREE.Vector3(0, 60, 0) },
      start: performance.now(),
      duration: 650
    };
  }

  // ---- labels -------------------------------------------------------------
  const labelLayer = document.createElement('div');
  labelLayer.className = 'leader-layer';
  canvas.parentElement.appendChild(labelLayer);

  let lastLabelKey = '';

  function updateLabels() {
    // Rebuilding DOM every frame is the most expensive thing on a phone: only
    // redo it when the camera actually moved or the selection changed.
    const key = state.highlighted.join(',') + '|' +
      camera.position.x.toFixed(1) + ',' + camera.position.y.toFixed(1) + ',' + camera.position.z.toFixed(1);
    if (key === lastLabelKey) return;
    lastLabelKey = key;

    labelLayer.innerHTML = '';
    const rect = canvas.getBoundingClientRect();

    // Parts a few centimetres apart project onto the same spot: place the labels
    // first, then push overlapping ones down so each stays readable.
    const entries = [];
    for (const id of state.highlighted.slice(0, 3)) {
      const mesh = partMeshes.get(id);
      if (!mesh || !mesh.visible) continue;
      const part = state.partsById.get(id);
      if (!part) continue;
      const v = mesh.userData.anchor.clone().project(camera);
      if (v.z > 1) continue;
      entries.push({
        id,
        part,
        x: Math.max(130, Math.min(rect.width - 130, (v.x * 0.5 + 0.5) * rect.width)),
        y: Math.max(30, Math.min(rect.height - 30, (-v.y * 0.5 + 0.5) * rect.height))
      });
    }

    entries.sort((a, b) => a.y - b.y);
    for (let i = 1; i < entries.length; i++) {
      if (Math.abs(entries[i].x - entries[i - 1].x) < 210 &&
          Math.abs(entries[i].y - entries[i - 1].y) < 44) {
        entries[i].y = Math.min(rect.height - 30, entries[i - 1].y + 46);
      }
    }

    for (let index = 0; index < entries.length; index++) {
      const entry = entries[index];
      const el = document.createElement('div');

      if (style === 'schematic') {
        // The list already carries the names: the car only needs "1, 2, 3".
        el.className = 'marker-num' + (entry.id === state.highlighted[0] ? ' primary' : '');
        el.textContent = String(index + 1);
      } else {
        el.className = 'leader-label' + (entry.id === state.highlighted[0] ? ' primary' : '');
        el.innerHTML = `<b>${entry.part.ka}</b><span>${entry.part.en}</span>`;
      }

      el.style.left = `${entry.x}px`;
      el.style.top = `${entry.y}px`;
      labelLayer.appendChild(el);
    }
  }

  // ---- loop ---------------------------------------------------------------
  function resize() {
    const rect = canvas.getBoundingClientRect();
    const w = Math.max(1, Math.round(rect.width));
    const h = Math.max(1, Math.round(rect.height));
    if (canvas.width !== w * renderer.getPixelRatio() || canvas.height !== h * renderer.getPixelRatio()) {
      renderer.setSize(w, h, false);
      camera.aspect = w / h;
      camera.updateProjectionMatrix();
    }
  }

  let frames = 0;
  let fpsValue = 0;
  let fpsSince = performance.now();

  function frame(now) {
    resize();
    frames++;
    if (now - fpsSince > 1000) {
      fpsValue = Math.round((frames * 1000) / (now - fpsSince));
      frames = 0;
      fpsSince = now;
    }
    if (tween) {
      const t = Math.min(1, (now - tween.start) / tween.duration);
      const e = 1 - Math.pow(1 - t, 3);
      camera.position.lerpVectors(tween.from.pos, tween.to.pos, e);
      controls.target.lerpVectors(tween.from.target, tween.to.target, e);
      if (t >= 1) tween = null;
    }
    controls.update();
    updateLabels();
    renderer.render(scene, camera);
    requestAnimationFrame(frame);
  }

  // ---- init ---------------------------------------------------------------
  buildBody(BODY.sedan);
  requestAnimationFrame(frame);

  return {
    setData,
    setVehicle,
    rebuildParts,
    highlight,
    setMode,
    setStyle,
    highlightSystem,
    preset,
    flyTo,
    stats: () => ({
      fps: fpsValue,
      calls: renderer.info.render.calls,
      triangles: renderer.info.render.triangles,
      parts: partMeshes.size
    }),
    get parts() { return partMeshes; }
  };
}

// ---------------------------------------------------------------------------
function buildStudioEnvironment(renderer) {
  const env = new THREE.Scene();
  env.background = new THREE.Color(0x030507);

  const plane = new THREE.PlaneGeometry(1, 1);
  const panel = (w, h, intensity, pos, rot) => {
    const mat = new THREE.MeshBasicMaterial({ color: new THREE.Color(intensity, intensity, intensity) });
    const mesh = new THREE.Mesh(plane, mat);
    mesh.scale.set(w, h, 1);
    mesh.position.set(...pos);
    mesh.rotation.set(...rot);
    env.add(mesh);
  };

  panel(900, 500, 9, [0, 700, 0], [Math.PI / 2, 0, 0]);        // top softbox
  panel(500, 700, 4.2, [-700, 330, 260], [0, Math.PI / 2, 0]); // left strip
  panel(420, 620, 3, [760, 300, -140], [0, -Math.PI / 2, 0]);  // right fill
  panel(1200, 260, 1.2, [0, 120, -900], [0, 0, 0]);            // rear wall

  const pmrem = new THREE.PMREMGenerator(renderer);
  const target = pmrem.fromScene(env, 0.03);
  pmrem.dispose();
  return target.texture;
}

function contactShadowTexture() {
  const c = document.createElement('canvas');
  c.width = 256;
  c.height = 512;
  const ctx = c.getContext('2d');
  const g = ctx.createRadialGradient(128, 256, 10, 128, 256, 250);
  g.addColorStop(0, 'rgba(0,0,0,0.75)');
  g.addColorStop(0.55, 'rgba(0,0,0,0.35)');
  g.addColorStop(1, 'rgba(0,0,0,0)');
  ctx.fillStyle = g;
  ctx.fillRect(0, 0, 256, 512);
  const tex = new THREE.CanvasTexture(c);
  tex.colorSpace = THREE.SRGBColorSpace;
  return tex;
}
