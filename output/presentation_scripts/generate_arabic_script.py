from pathlib import Path
import html
import shutil


ROOT = Path(__file__).resolve().parent
ASSETS = ROOT / "assets"
ASSETS.mkdir(parents=True, exist_ok=True)

rendered = Path(__file__).resolve().parents[2] / ".tmp" / "pdfs" / "rendered"
if rendered.exists():
    for image in rendered.glob("slide_*.png"):
        shutil.copy2(image, ASSETS / image.name)


slides = [
    (1, "Scan-To-BIM Studio", "افتتاحية المشروع", """
السلام عليكم، إحنا النهارده بنعرض مشروع Scan-To-BIM Studio.
الفكرة ببساطة إن عندنا مسح ثلاثي الأبعاد خام للمكان، أو Point Cloud، وعايزين نحوله من مجرد نقط إلى عناصر BIM مفهومة وقابلة للرسم داخل Revit.

المهم في المشروع إننا مش عاملين Viewer للنقط فقط. إحنا عاملين Pipeline كامل:
قراءة للملف، تنظيف وتقليل كثافة، تقسيم المشهد إلى أجزاء، تصنيف العناصر، مراجعة بالذكاء الاصطناعي، وفي النهاية إنشاء عناصر Revit حقيقية مثل الحوائط والأبواب والشبابيك والأعمدة.

فطول العرض خليكوا فاكرين الجملة دي: إحنا بنحوّل الواقع الخام إلى عناصر Revit قابلة للمراجعة، مش بنرسم من الصفر يدويًا.
"""),
    (2, "Meet Our Team", "تعريف سريع بالفريق", """
في السلايد دي بنعرّف الفريق. نقطة القوة عندنا إن خلفياتنا مرتبطة بالـ AEC، يعني إحنا فاهمين المشكلة من ناحية معمارية وإنشائية، وفي نفس الوقت بنبني حل برمجي.

وده مهم لأن Scan-To-BIM مش مشكلة Software فقط. لازم نفهم إيه معنى باب صحيح معماريًا، وإيه معنى شباك aligned، وإيه معنى عمود بين غرفتين، وبعدها نحول الفهم ده إلى Rules وValidation جوه النظام.
"""),
    (3, "The Problem", "تمهيد للمشكلة", """
المشكلة الأساسية إن معظم المباني القائمة لا تملك BIM Model موثوق.
لما نحتاج Renovation أو Facility Management أو Operation and Maintenance، بنرجع للموقع ونعمل Scan.

لكن الـ Scan يطلع Point Cloud: ملايين النقط، كل نقطة لها X وY وZ، لكن مفيش معنى. النقطة لا تعرف إنها حائط أو باب أو شباك.
هنا تأتي صعوبة Scan-To-BIM: إزاي نحول بيانات هندسية خام إلى عناصر BIM ذكية.
"""),
    (4, "Table of Content", "خريطة العرض", """
العرض ماشي كقصة واضحة:
أولًا نشرح المشكلة والسوق، ثم نشرح الـ Standard Scan-To-BIM Workflow، وبعدها ندخل على Approach بتاعنا مرحلة بمرحلة.

بعد كده نعرض الـ Backend Architecture والـ AI Contract والـ Revit Add-in، ثم نعمل Live Demo، وفي الآخر نتكلم بصراحة عن Current Limitations وFuture Directions.
"""),
    (5, "What Is Scan-To-BIM?", "تعريف Point Cloud وBIM وScan-To-BIM", """
خلينا نبدأ بالتعريفات.
Point Cloud هو تمثيل خام للمكان: نقاط كثيرة جدًا في الفراغ، وأحيانًا معها ألوان أو Intensity.

BIM مختلف تمامًا. BIM عبارة عن عناصر لها معنى: Wall له Type وLevel وHeight، Door له Host وWidth وHeight، Window له Sill Level.

Scan-To-BIM هو تحويل الـ Point Cloud الخام إلى BIM Model منظم ومفيد. وده مهم جدًا للمباني القائمة، خصوصًا في الترميم، التشغيل والصيانة، والتحقق من التنفيذ.
"""),
    (6, "Manual Workflow Burden", "عبء الطريقة اليدوية", """
الطريقة التقليدية بطيئة ومكلفة:
نمسح الموقع، ننظف البيانات، ندخلها في برامج مثل ReCap أو CloudWorx، وبعدها شخص متخصص يبدأ يرسم داخل Revit يدويًا.

المشكلة هنا ليست الوقت فقط، لكن كمان احتمالية الخطأ. كل باب وكل شباك وكل حائط يحتاج قرار يدوي.

هدف مشروعنا مش إلغاء دور المهندس، لكن تغيير دوره من Modeling from scratch إلى Reviewing and correcting.
"""),
    (7, "Project Objectives & Scope", "أهداف وحدود المشروع", """
هدفنا الأساسي هو تحويل Raw Indoor Point Cloud إلى Native Revit Elements قابلة للمراجعة.

استخدمنا Hybrid Approach:
قواعد هندسية deterministic، مع Deep Learning Semantic Segmentation، ومعاهم LLM Contract Layer للمراجعة والتخطيط.

النطاق الحالي Single-room indoor scans، والعناصر المستهدفة هي:
Walls, Floors, Ceilings, Doors, Windows, Columns, Beams.

وخارج النطاق حاليًا: MEP، Multi-room registration الكامل، والأثاث كعناصر BIM نهائية.
"""),
    (8, "Market Context", "انتقال لسياق السوق", """
هنا أنا بنقل الكلام من “المشكلة التقنية” إلى “ليه المشكلة دي مهمة في السوق”.

الفكرة إن شركات كثيرة بدأت تعتمد على BIM في التصميم والتشغيل والصيانة، وفي نفس الوقت عندنا مباني قائمة كثيرة جدًا ليس لها BIM Model دقيق. فلو شركة عايزة تعمل Renovation أو Facility Management أو Digital Twin، أول خطوة غالبًا تكون Reality Capture: نعمل Scan للمكان ونطلع Point Cloud.

لكن الـ Point Cloud لوحده مش كفاية. هو مجرد ملايين النقط، وليس عناصر Revit. لذلك السوق محتاج أدوات تقلل الزمن بين “المسح” و“الموديل القابل للاستخدام”.

النقطة التي أحب أقولها هنا:
المشروع مش بيحاول ينافس Revit، بالعكس هو بيكمل Revit. إحنا بنبني طبقة ذكية تساعد المهندس ينتقل من raw scan إلى عناصر Native داخل Revit بسرعة وبمراجعة واضحة.

وفي السوق يوجد حلول كثيرة، لكن كثير منها إما مكلف، أو مغلق Black-box، أو يعطيك نتيجة بدون ما تفهم كل قرار اتاخد. إحنا مركزين على Workflow قابل للفحص: كل مرحلة تطلع Artifact، وكل قرار له Evidence، والمستخدم يراجع قبل الرسم.
"""),
    (9, "Existing Solutions", "أمثلة من الحلول الحالية", """
في السلايد دي أقدر أقول إن الحلول الموجودة تؤكد أن المجال مهم فعلًا، لكن كل حل له تركيز مختلف.

بعض الأدوات تركز على عرض الـ Point Cloud ومساعدة المستخدم يرسم يدويًا. أدوات أخرى تحاول تعمل Automation أكثر، وبعض الأبحاث تركز فقط على Semantic Segmentation أو Deep Learning بدون Integration كامل مع Revit.

المهم هنا إننا لا نقول إننا أول ناس فكروا في Scan-To-BIM. إحنا بنقول إن مساهمتنا في الـ Prototype ده هي تجميع الـ workflow كامل:
قراءة scan، preprocessing، segmentation، classification، review، ثم Revit-native creation.

والفرق المهم أن عندنا explainability:
لو عنصر اتصنف Wall أو Door أو Window، نقدر نرجع للـ CSV والـ JSON والـ evidence ونفهم السبب. ولو Confidence قليل، العنصر يدخل Review بدل ما يترسم غلط.
"""),
    (10, "Why Scan-To-BIM Studio?", "ما الذي يميز مشروعنا؟", """
هنا أشرح لماذا مشروعنا مختلف.

أول نقطة: Hybrid workflow.
إحنا لا نعتمد على AI فقط، ولا على Geometry فقط. الـ Geometry ممتازة في أشياء مثل الحوائط والأسقف والأرضيات لأنها تعتمد على الاتجاهات والاستواء والأبعاد. والـ Deep Learning يساعد في الحالات التي يكون فيها الشكل ناقص أو فيه noise. بعد ذلك Fusion Policy تجمع الاثنين وتقرر.

ثاني نقطة: Human-in-the-loop.
المشروع لا يقول “اضغط زر وهيطلع موديل مثالي”. بدل ذلك يقول: النظام يقترح، يصنف، يجهز خطة، والمهندس يراجع. ده واقعي أكثر معماريًا وهندسيًا.

ثالث نقطة: LLM Contract Layer.
الـ LLM عندنا ليس حرًا يرسم أو يخترع Coordinates. هو يقرأ Candidates مختصرة ومحمية، ويقترح Action Plan من نوع create/review/ignore. بعد ذلك طبقة deterministic ترجع للـ geometry الأصلية وتتحقق منها.

رابع نقطة وهي المهمة في الديمو:
كل ده داخل Revit Add-in. يعني المستخدم لا يخرج من Revit ويبدأ ينقل ملفات يدويًا. الواجهة موجودة داخل Revit، والنتيجة النهائية تكون Native Revit Elements.
"""),
    (11, "Market Opportunity", "لماذا الفرصة موجودة؟", """
الفرصة موجودة لأن ثلاث حاجات بتحصل في نفس الوقت.

أولًا: BIM adoption يزيد. الشركات والجهات المالكة تريد موديلات رقمية لإدارة المباني وليس فقط رسومات 2D.

ثانيًا: Reality Capture أصبح أسهل وأرخص. أجهزة الليزر سكان والموبايل ليدار والتصوير ثلاثي الأبعاد جعلت جمع البيانات أسرع.

ثالثًا: معظم المباني القائمة ليست مبنية أصلًا من BIM. يعني عندنا gap كبير بين الواقع الموجود في الموقع وبين النموذج الرقمي المطلوب.

Scan-To-BIM Studio يدخل في هذه الفجوة:
بدل ما مهندس يقعد يرسم كل حاجة من الصفر، النظام يعطيه بداية ذكية ومراجعة، فيقل الوقت وتقل الأخطاء، مع بقاء القرار النهائي عند المهندس.
"""),
    (12, "Existing Solutions in the Market", "شرح الأدوات الموجودة في السوق", """
في السلايد دي أنا لا أريد أقرأ أسماء الأدوات فقط، لكن أوضح للجمهور إننا درسنا الموجود في السوق وفهمنا أين تقف فكرتنا.

على اليمين عندنا نوعين من الحلول:
Commercial tools، يعني أدوات تجارية جاهزة أو شبه جاهزة للاستخدام في الشركات.
Research tools، يعني أدوات أو أبحاث أكاديمية تثبت أفكار تقنية مهمة لكنها غالبًا ليست منتجًا كاملًا للمستخدم النهائي.

بالنسبة للأدوات التجارية:
Aurivus تقدم Scan-to-BIM بمساعدة AI، وتركز على تحويل المسح إلى عناصر BIM بشكل أسرع.
EdgeWise معروفة في pipework والعناصر الإنشائية، وتساعد في نمذجة عناصر معينة بصورة شبه أوتوماتيكية.
FARO As-Built مرتبطة بأجهزة FARO وتركز على assisted modelling، يعني تساعد المستخدم يرسم من الـ scan بدل أن ترسم كل شيء وحدها.

أما ناحية البحث:
BIMStruct مثال على pipeline بحثي يستخدم reconstruction وفهم هندسي لتحويل scan إلى BIM.
Cloud2BIM يركز على geometric rules وتصدير IFC، يعني يعتمد أكثر على القواعد الهندسية وتحويلها لتمثيل BIM.

الرسالة التي أقولها هنا:
وجود هذه الأدوات يثبت أن المشكلة حقيقية ومهمة، لكن كل أداة لها زاوية. بعضهم قوي تجاريًا لكنه مغلق Black-box، وبعضهم قوي بحثيًا لكنه ليس workflow كامل داخل Revit.

Scan-To-BIM Studio يحاول يأخذ أفضل ما في الاتجاهين:
من السوق نأخذ فكرة أن المستخدم يحتاج workflow عملي.
ومن البحث نأخذ فكرة الـ segmentation والـ classification والقواعد الهندسية.
ثم نضيف عليها نقطة مهمة عندنا: Revit Add-in + Review + Validated Action Plan، بحيث لا يتم رسم عنصر داخل Revit إلا بعد مراجعة وخطة واضحة.

الجملة المختصرة التي ممكن أختم بها السلايد:
نحن لا نقدم مجرد classifier، ولا مجرد viewer. نحن نقدم workflow منظم من scan إلى Revit elements مع قابلية مراجعة في كل خطوة.
"""),
    (13, "Standard Scan-To-BIM Workflow", "مقدمة للبايبلاين القياسي", """
قبل أن نشرح حلنا، نعرض الـ Workflow القياسي:
Capture، Cleaning، Segmentation، Semantic Interpretation، ثم BIM Modeling.

مشروعنا يتبع نفس الفكرة العامة، لكنه يضيف Safety وReview وRevit-native execution.
"""),
    (14, "Industry-Standard Approach", "المراحل القياسية في الأدبيات", """
الأبحاث توضح أن Scan-To-BIM يبدأ بتنظيف وتقليل بيانات، ثم Semantic Segmentation، ثم تحويل إلى نموذج BIM.

إحنا أخذنا هذا المنطق، لكن بدل تحويل مباشر وخطر، بننتج Artifacts قابلة للفحص، وبعدها Action Plan آمن للرسم في Revit.
"""),
    (15, "Semantic Segmentation Challenge", "لماذا التصنيف صعب؟", """
الـ Point Cloud في الواقع ليس مثاليًا:
فيه Noise، Occlusion، Reflection، ونقص في البيانات.

Geometry-based methods سريعة ومفهومة، لكنها تتعب مع المشاهد الناقصة.
Deep Learning أفضل في التعرف على Patterns، لكنه أقل شفافية ويتأثر بالداتا.

لذلك استخدمنا Hybrid Fusion:
الهندسة تعطينا تفسيرًا، والـ AI يعطي دعمًا في الحالات الغامضة.
"""),
    (16, "From Reality to Data", "صيغ بيانات المسح", """
الـ Point Cloud قد يأتي بصيغ مختلفة مثل XYZ, TXT, E57, LAS, LAZ.

في المشروع تعاملنا مع صيغ نصية وE57، والهدف إن الـ Pipeline يبدأ من Raw Scan، وليس من BIM أو CAD جاهز.
"""),
    (17, "Our Approach", "بداية شرح الحل", """
من هنا نبدأ شرح الحل الخاص بنا.
سنمشي من أول قراءة الـ Point Cloud إلى إنشاء العناصر داخل Revit.

الفكرة العامة: كل مرحلة تضيف معنى أو تقلل خطأ، ولا توجد مرحلة ترسم مباشرة بدون Validation.
"""),
    (18, "Architecture at a Glance", "نظرة عامة على المعمارية", """
المعمارية تتكون من ثلاث طبقات:

Backend Pipeline لمعالجة الـ Point Cloud.
AI Sidecar للتخطيط والمراجعة.
Revit Studio Add-in للواجهة والرسم.

الـ API المحلي يدير Jobs وArtifacts، والـ Revit Add-in لا يرسم إلا من Action Plan متحقق منه.
"""),
    (19, "Technology Stack", "التقنيات المستخدمة", """
استخدمنا .NET للـ Backend وRevit Add-in، لأن Revit API أساسًا .NET.
واستخدمنا Python لمراحل هندسية وML، لأن معالجة Point Clouds والـ Scripts العلمية أسهل هناك.

الواجهة React داخل WebView2، والـ LLM محلي من خلال Ollama.
"""),
    (20, "Stage 1: Reading the Point Cloud", "قراءة البيانات الخام", """
أول مرحلة هي قراءة الـ Point Cloud وتحويله إلى شكل موحد داخل الـ Pipeline.

هنا لا نصنف ولا نرسم. فقط نحمل البيانات ونجهزها للمعالجة التالية.
"""),
    (21, "Stage 2: Voxel Downsampling", "تقليل الكثافة والتنظيف الأولي", """
الـ Point Cloud الخام قد يكون ضخم جدًا.
لذلك نستخدم Statistical Outlier Removal لإزالة النقط الشاذة، ثم Voxel Grid Downsampling.

ببساطة، نقسم الفراغ إلى مكعبات صغيرة، ونأخذ نقطة ممثلة لكل مكعب.
هذا يقلل الحجم ويحافظ على الشكل العام، ويجعل المراحل التالية أسرع.
"""),
    (22, "Stage 3: Scan Quality Preflight", "فحص جودة المسح", """
قبل التصنيف، نحتاج نفهم جودة المشهد:
أين الأرضية؟ أين السقف؟ هل الارتفاع منطقي؟ هل البيانات ناقصة؟

Preflight يعطي Context للمراحل التالية، ويساعدنا نمنع قرارات خاطئة مبكرًا.
"""),
    (23, "KD-tree Neighbourhoods", "البحث عن الجيران بكفاءة", """
كثير من العمليات تسأل: ما أقرب النقاط لهذه النقطة؟
لو بحثنا يدويًا في كل النقاط سيكون بطيئًا جدًا.

KD-tree يقسم الفراغ بطريقة تجعل البحث عن أقرب الجيران أسرع.
نستخدمه في Normal Estimation، Noise Removal، وSegmentation.
"""),
    (24, "Normal Estimation", "حساب اتجاه السطح", """
لكل نقطة نأخذ الجيران حولها ونطبق PCA.
أصغر اتجاه في التغير يعطينا Surface Normal.

الـ Normal يخبرنا هل السطح أفقي أو رأسي أو مائل.
وهذا مهم جدًا للتفرقة بين أرضية وسقف وحائط.
"""),
    (25, "DBSCAN Noise Removal", "إزالة الضوضاء", """
DBSCAN يميز بين نقاط لها كثافة محلية ونقاط معزولة.

النقاط التي لا تنتمي لأي Cluster غالبًا Noise أو Scan artifacts.
إزالتها تجعل Segmentation والتصنيف أكثر استقرارًا.
"""),
    (26, "Region-Growing Segmentation", "تقسيم المشهد إلى أجزاء", """
في هذه المرحلة نحول ملايين النقاط إلى Segments.

نبدأ من نقطة Smooth، ونضيف جيرانها إذا كان اتجاه الـ Normal قريب والـ Curvature مناسب.

الناتج Segment له Bounding Box وCentroid وNormal وPoint Count.
وهذه الـ Segments هي الوحدات التي نصنفها لاحقًا.
"""),
    (27, "PCA Feature Extraction", "استخراج خصائص كل Segment", """
لكل Segment نستخرج Features مثل:
Linearity, Planarity, Sphericity, Verticality, Area, Bounding Box.

هذه الخصائص تساعد Rule Classifier يفهم:
هل هذا العنصر مسطح مثل الحائط؟ أفقي مثل الأرض؟ طويل ورفيع؟ قريب من حدود الغرفة؟
"""),
    (28, "Geometry-Based Classification", "التصنيف بالقواعد الهندسية", """
هذه هي الطبقة deterministic.
القواعد الهندسية تفسر الـ Segment بناءً على شكله ومكانه.

ميزتها أنها Explainable:
نقدر نعرف لماذا اعتبرنا هذا Wall أو Floor أو ReviewRequired.

لكنها ليست كافية وحدها، خصوصًا مع الأبواب والأعمدة والكمرات.
"""),
    (29, "RandLA-Net Semantic Segmentation", "التصنيف بالتعلم العميق", """
RandLA-Net يعطي Label لكل نقطة.
لكن Pipeline عندنا يعمل على Segments، لذلك نجمع تصويت النقاط داخل كل Segment.

نقبل Label من الموديل فقط إذا حقق Coverage وVote Ratio وMean Confidence.
هذا يمنع نقاط قليلة خاطئة من تغيير تصنيف Segment كامل.
"""),
    (30, "Fusion Policy", "دمج الهندسة مع الذكاء الاصطناعي", """
هنا يحدث القرار النهائي.

لو RandLA واثق في عناصر مهمة مثل Door, Window, Beam, Column, Wall، يمكن أن يأخذ أولوية.
لكن لو Geometry فقط قالت إن هذا Door أو Column بدون دعم كافي، نضعه ReviewRequired بدل التنفيذ المباشر.

أضفنا أيضًا Column Fragment Recovery:
لو العمود انقسم إلى أجزاء، جزء Column وجزء Wall أو Review، وكانوا قريبين ورأسيين وFootprint صغير، نعيد تجميعهم كعمود.
"""),
    (31, "Results Comparison", "لماذا Fusion أفضل؟", """
RandLA فقط قد يعرف نوع العنصر لكنه قد لا يحافظ على الحدود بدقة.
Geometry فقط يحافظ على الشكل لكنه قد يخطئ في المعنى.

Fusion يحاول أخذ أفضل ما في الاثنين:
حدود هندسية مفهومة مع دعم Semantic من Deep Learning.
"""),
    (32, "BIM Export Artifacts", "مخرجات الباك إند", """
بعد التصنيف، Backend يكتب Artifacts.

عندنا CSV للتصنيف، Semantic XYZ ملون، BIM Handoff JSON، وAI Revit Review JSON.

النقطة المهمة: كل شيء قابل للمراجعة. لا توجد نتيجة مخفية أو Black-box.
"""),
    (33, "AI Contract Safety Boundary", "حدود الذكاء الاصطناعي", """
الـ LLM لا يرى Coordinates الخام ولا يرسم في Revit.

هو يرى Candidate ID وLabel وDimensions وConfidence، ويقترح قرارًا محدودًا مثل Create أو Review أو Ignore.

بعدها Sidecar deterministic يرجع Geometry الحقيقية من الـ Artifact، ويتحقق منها، ثم يكتب Action Plan.
"""),
    (34, "Local LLM Hosting", "تشغيل LLM محليًا", """
استخدمنا Ollama محليًا.
هذا مهم لأن Point Clouds قد تحتوي معلومات حساسة عن المبنى.

إذا كان الموديل متاحًا، يساعد في التخطيط والمراجعة.
وإذا لم يكن متاحًا، لا ينهار النظام بالكامل؛ يمكن الرجوع إلى مراجعة أو fallback deterministic.
"""),
    (35, "How LLM Is Used", "أدوار LLM داخل المشروع", """
الـ LLM يستخدم في مراجعة العناصر، دمج بعض Fragmented walls، كتابة أسباب القرارات، الرد على أسئلة المستخدم، وتفسير تعليمات مثل تجاهل الأعمدة أو الكمرات.

لكنه لا ينفذ أمر Revit مباشرة.
كل شيء يمر عبر Contract وValidation.
"""),
    (36, "Sidecar Validation", "بوابات الأمان", """
قبل كتابة Action Plan، القرارات تمر على عدة Safety Gates:
Schema validation، Source IDs، Completeness، Timeout، Truncation checks.

لو القرار ناقص أو غير صالح، لا يدخل Revit.
هذا يجعل النظام آمنًا وقابلًا للتشخيص.
"""),
    (37, "Revit Add-In Architecture", "ExternalEvent وRevit", """
دي من أهم السلايدز في جزئي، فهشرحها بهدوء.

الـ Revit Add-in عندنا مكوّن من جزئين داخل Revit:
أول جزء هو الواجهة التي يراها المستخدم، وهي React UI شغالة داخل WebView2. WebView2 يعني كأن عندي browser صغير جوه نافذة Revit، يعرض واجهة حديثة بدل WPF تقليدي فقط.

ثاني جزء هو كود .NET/C# المتصل بـ Revit API. ده الجزء الوحيد المسموح له فعليًا يخلق Wall أو Door أو Window داخل Revit.

المهم جدًا:
React UI لا ترسم في Revit مباشرة. هي مجرد واجهة: ترفع scan، تبدأ job، تعرض progress، تعرض النتائج، وتسمح للمستخدم يراجع.

ليه؟ لأن Revit API حساس جدًا. Autodesk Revit لا يسمح لأي thread خارجي أو JavaScript داخل WebView2 يعدّل الموديل مباشرة. التعديل لازم يحصل على Revit main thread ومن داخل Transaction صحيحة.

لذلك بنستخدم ExternalEvent.
الفكرة ببساطة:
الـ UI تقول: “المستخدم ضغط Draw”. الطلب يدخل Queue داخل الـ Add-in. بعد ذلك ExternalEvent ينبه Revit: “في طلب جاهز”. لما Revit يكون في حالة آمنة، ينفذ الـ handler على الـ main thread، يفتح Transaction، ويخلق العناصر.

فالجملة التي أقولها للجمهور:
WebView2 هي شاشة التحكم، لكن ExternalEvent هو الباب الآمن للدخول إلى Revit API.
"""),
    (38, "API & Job Lifecycle", "دورة حياة الـ Job", """
هنا أوضح دورة حياة الـ Job من أول المستخدم يضغط Process لحد الرسم.

أولًا المستخدم داخل Revit Add-in يختار scan أو room ويضغط Process.
React UI لا تشغل الـ pipeline بنفسها. هي تبعت request إلى Local Pipeline API، غالبًا endpoint محلي مثل localhost.

الـ API يعمل Job جديد، ويحفظ له ID، ثم يشغل مراحل الـ Backend:
قراءة الملف، تقليل الكثافة، preflight، normals، segmentation، classification، fusion، ثم BIM handoff artifacts.

أثناء الشغل، الـ UI تعمل polling كل فترة وتسأل:
الـ job وصل فين؟ كام percent؟ هل فيه failure؟ هل RandLA اشتغل ولا fallback؟

بعد ما الـ job ينجح، الـ API ينشر Artifacts:
ملفات مثل classified/segmented point cloud، segment_classifications.csv، ai_revit_review.json، action plan، وexecution preview.

بعدها المستخدم يدخل Review BIM:
يشوف العناصر، يقبل أو يعدّل أو يستبعد. لما يحفظ المراجعة، يتكتب reviewed action plan.

آخر خطوة هي Draw.
الـ UI تبعت للـ Add-in: “ارسم الخطة reviewed دي”. هنا Revit لا يقرأ الـ point cloud الخام، لكنه يقرأ Validated Action Plan. كل action فيه نوع العنصر، أبعاده، level، coordinates، وRevit family/type المطلوب.

الخلاصة:
API مسؤول عن المعالجة والملفات.
React UI مسؤولة عن العرض والمراجعة.
Revit Add-in مسؤول عن تنفيذ الرسم الآمن داخل Revit.
"""),
    (39, "LIVE DEMO", "سكريبت الديمو", """
في الديمو هنشوف الرحلة كاملة من Scan إلى Revit.

ابدأ بفتح Scan-To-BIM Studio داخل Revit، وقل:
“اللي قدامكم مش website منفصل، دي React UI شغالة داخل Revit Add-in باستخدام WebView2.”

بعدها اختر Scan أو Job، وقل:
“لما أضغط Process، الواجهة لا تعالج النقاط بنفسها. هي تبعت request للـ Backend API المحلي، والـ API يبدأ pipeline job.”

أثناء المعالجة، اربط ما يحدث بالمراحل:
Reading, Filtering, Segmentation, Classification, Fusion, BIM Handoff.

عندما تظهر النتائج الملونة، اشرح أن كل لون يمثل Label: Wall, Floor, Ceiling, Door, Window, Column, Beam أو ReviewRequired.

بعد ذلك افتح Review أو Action Plan، ووضح:
“أي عنصر confidence بتاعه ضعيف أو محتاج قرار هندسي لا يترسم تلقائيًا. يدخل Review. هنا دور المهندس.”

بعد المراجعة، اضغط Draw وقل:
“دلوقتي الواجهة تبعت draw request للـ Add-in. الطلب يدخل queue، وExternalEvent ينفذه داخل Revit main thread.”

عند الرسم في Revit، قل:
“هنا Revit لا يرسم من Point Cloud مباشرة. هو يرسم من Validated Reviewed Action Plan. عشان كده النتيجة Native Revit Elements وليست مجرد mesh أو صورة.”

لو ظهرت مشكلة أو عنصر يحتاج تعديل، هذا طبيعي في Prototype. المهم أن النظام يعطي Artifacts قابلة للتشخيص، وليس نتيجة صامتة.
اختم الديمو بجملة:
الهدف هو نقل المستخدم من Modeling from scratch إلى Review and correction.
"""),
    (40, "Pipeline Recap Diagram", "شرح السلايد بعد الديمو", """
بعد الديمو، استخدم هذا السلايد لتثبيت الصورة في ذهن الجمهور.
قول لهم: “خلينا نفك الزر الواحد اللي ضغطناه في الديمو ونشوف خلفه إيه.”

ابدأ من اليسار:
Input Scan يدخل إلى Backend.
ثم Read Point Cloud لتوحيد البيانات.
بعدها Voxel Downsampling وPreflight لتقليل الحجم وفهم جودة المشهد.

ثم Normal Estimation وDBSCAN وRegion Growing لتقسيم النقاط إلى Segments.
بعدها PCA Features وGeometry Rules لفهم الشكل.

ثم RandLA-Net يعطي Semantic Support، وSegment Vote Aggregation يحول point predictions إلى segment-level evidence.

Fusion Policy يقرر: هل نثق في AI؟ هل نحتاج Review؟ هل Geometry كافية؟

بعدها BIM Handoff JSON وAI Sidecar Planning، ثم Revit ExternalEvent، وأخيرًا Native Revit Elements.

الجملة المهمة:
الديمو يبدو كزر واحد، لكن خلفه سلسلة Safety Gates وArtifacts. كل مرحلة قابلة للمراجعة.

ممكن تضيف تشبيه بسيط:
الـ Backend مثل فريق تحليل يجهز تقرير هندسي، والـ Revit Add-in مثل المهندس الذي يقرأ التقرير وينفذه داخل Revit بالطريقة الصحيحة.
"""),
    (41, "Current Limitations & Future Directions", "تمهيد للحدود", """
بعد الديمو، لازم نكون صريحين.
Scan-To-BIM من Raw Point Cloud مشكلة صعبة، والنتيجة ليست Commercial one-click solution بعد.

لكن ما أثبتناه هو Feasibility:
البيانات الخام تدخل، الـ Pipeline ينتج Artifacts، المستخدم يراجع، وRevit يرسم عناصر Native.

هنا مهم ما نضعفش المشروع، لكن نكون واقعيين.
أقول:
“قيمة المشروع ليست أنه حل كل الحالات 100%. قيمته أنه بنى workflow كامل قابل للتطوير: من scan، إلى backend processing، إلى AI-assisted review، إلى Revit-native execution.”
"""),
    (42, "Limitations and Future Work", "شرح الحدود والمستقبل", """
عندنا ثلاث حدود رئيسية:

أولًا Single-room scope:
حاليًا النظام يركز على غرفة أو Queue محدود. المبنى الكامل يحتاج Multi-room Registration وربط Coordinate Systems.

ثانيًا Dataset Generalisation:
RandLA مدرب على S3DIS، لذلك الأداء قد يختلف في مباني مختلفة مثل مستشفيات أو مباني تراثية أو صناعية.

ثالثًا Limited Structural Visibility:
الـ Point Cloud يرى الأسطح الظاهرة فقط. لا يمكنه معرفة سمك حائط مخفي أو تفاصيل إنشائية غير ظاهرة.

Future work:
تدريب على Dataset أوسع، دعم Multi-room registration، وإمكانية SaaS بحيث المعالجة الثقيلة تتم على Cloud Backend آمن، وRevit Add-in يبقى واجهة مراجعة ورسم.

لو هشرح المستقبل بالنسبة للـ Revit Add-in تحديدًا:
الـ Add-in ممكن يبقى مركز التحكم الأساسي. المستخدم يرفع scan، يتابع jobs، يراجع العناصر، ويضغط Draw، وكل ده من داخل Revit.

أما المعالجة الثقيلة مثل RandLA inference أو large point cloud processing، فممكن مستقبلًا تنتقل إلى Cloud أو workstation أقوى. المهم أن contract بين backend وRevit يفضل واضح:
backend يطلع reviewed action plan، وRevit Add-in ينفذ فقط الخطة المتحققة.
"""),
    (43, "References 1", "المراجع", """
في المراجع لا نحتاج قراءة كل مصدر.
قل إن المشروع اعتمد على أدبيات حديثة في Scan-To-BIM، وعلى أبحاث في Semantic Segmentation وPoint Cloud Processing.
"""),
    (44, "References 2", "مراجع السوق والـ Segmentation", """
هذه المراجع تدعم مراحل مثل Segmentation وRegion Growing وMarket Context.
المقصود أن اختياراتنا التقنية ليست عشوائية، بل مبنية على Methods معروفة.
"""),
    (45, "References 3", "مراجع DBSCAN وRandLA", """
هنا توجد مراجع DBSCAN وRandLA-Net ودراسات حديثة عن Automation.
اربطها بالمراحل التي شرحناها: Noise Removal وDeep Learning Semantic Segmentation.
"""),
    (46, "References 4", "مراجع Normals وPCA Features", """
هذه المراجع تدعم Normal Estimation وPCA Feature Extraction.
وهي المراحل التي تسمح لنا بفهم هل الـ Segment رأسي أو أفقي أو خطي أو مسطح.
"""),
    (47, "Thanks", "الخاتمة", """
اختم بجملة واضحة:
Scan-To-BIM Studio يحول Point Cloud خام إلى Revit Elements قابلة للمراجعة.

قوة المشروع في الجمع بين Geometry، Deep Learning، LLM Contract، وRevit-native execution.

الهدف ليس استبدال المهندس، بل تقليل العمل اليدوي وجعل القرار قابلًا للمراجعة.
شكرًا، ومستعدين للأسئلة.
"""),
]


css = """
body{margin:0;background:#f3f4f6;color:#111827;font-family:'Segoe UI',Tahoma,Arial,sans-serif;direction:rtl;line-height:1.8}
header{background:linear-gradient(135deg,#111827,#1e3a8a);color:#fff;padding:30px 44px}
header h1{margin:0 0 8px;font-size:34px} header p{margin:0;color:#dbeafe}
.wrap{max-width:1180px;margin:auto;padding:28px}
.notice{background:#fff7ed;border:1px solid #fed7aa;border-radius:16px;padding:18px 22px;margin-bottom:24px}
.toc{background:white;border-radius:16px;padding:18px;margin-bottom:24px;box-shadow:0 2px 10px #0001}
.toc a{display:inline-block;margin:4px;padding:6px 10px;border-radius:999px;background:#dbeafe;color:#1d4ed8;text-decoration:none;font-size:13px}
.slide{background:white;border-radius:18px;margin:24px 0;padding:22px;box-shadow:0 8px 24px #00000012;border:1px solid #e5e7eb}
.important{border:2px solid #2563eb;background:linear-gradient(180deg,#fff,#eff6ff)}
.grid{display:grid;grid-template-columns:310px 1fr;gap:22px;align-items:start;direction:ltr}
.meta{direction:rtl}.thumb{width:100%;border-radius:12px;border:1px solid #ddd}
.badge{display:inline-block;background:#dbeafe;color:#1e40af;border-radius:999px;padding:4px 12px;font-weight:700}
h2{font-size:27px;margin:10px 0 6px}.goal{color:#64748b;font-weight:700;margin-bottom:12px}
.script{white-space:pre-line;background:#f8fafc;border-right:5px solid #2563eb;border-radius:12px;padding:16px;font-size:18px}
@media(max-width:850px){.grid{grid-template-columns:1fr}.wrap{padding:14px}header{padding:22px}}
@media print{.toc{display:none}.slide{break-inside:avoid;box-shadow:none}.script{font-size:14px}}
"""


parts = [
    "<!doctype html><html lang='ar' dir='rtl'><head><meta charset='utf-8'>",
    "<meta name='viewport' content='width=device-width, initial-scale=1'>",
    "<title>سكريبت عرض Scan-To-BIM Studio</title>",
    f"<style>{css}</style></head><body>",
    "<header><h1>سكريبت عرض Scan-To-BIM Studio</h1><p>شرح عربي لكل سلايد - مع تفصيل خاص للديمو والسلايدات بعده</p></header>",
    "<main class='wrap'>",
    "<div class='notice'><b>مهم:</b> هذا الملف عربي بالكامل. لو ظهر أي نص كعلامات استفهام، افتحه بمتصفح حديث وتأكد أن ترميز الصفحة UTF-8.</div>",
    "<nav class='toc'><b>فهرس سريع:</b><br>",
]

for n, title, _, _ in slides:
    parts.append(f"<a href='#slide-{n:02d}'>{n}. {html.escape(title)}</a>")
parts.append("</nav>")

for n, title, goal, script in slides:
    klass = "slide important" if n in {39, 40, 41, 42} else "slide"
    parts.append(f"""
<section class="{klass}" id="slide-{n:02d}">
  <div class="grid">
    <div><img class="thumb" src="assets/slide_{n:02d}.png" alt="Slide {n}"></div>
    <div class="meta">
      <span class="badge">Slide {n}</span>
      <h2>{html.escape(title)}</h2>
      <div class="goal">هدف السلايد: {html.escape(goal)}</div>
      <div class="script">{html.escape(script.strip())}</div>
    </div>
  </div>
</section>
""")

parts.append("</main></body></html>")
(ROOT / "scan_to_bim_speaker_script.html").write_text("\n".join(parts), encoding="utf-8")
print(ROOT / "scan_to_bim_speaker_script.html")
