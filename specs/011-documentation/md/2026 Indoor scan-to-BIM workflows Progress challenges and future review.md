# Research Review Summary

1. Paper content:

**- Introduction Summary:**

Noting that indoor spatial connectivity is derived based on the positions of all connectivity components (i.e., doors, stairs, elevators), physical properties refer to 3D dimensions, materials, strength levels, fire ratings, etc ., as well as for the identification of connectivity components, structural components, enclosure components, and spatial understanding, semantic information of components is required.

summary: identify connectivity components , structural components, enclosure components , (segmentation?)
analyze spatial understanding  (analyze relation of segmented components?)
relate the components to information (reach a conclusion what each segment is?)

manual methods:; 
commercial software (e.g., CloudCompare, Realwork) 
to perform point cloud processing, ex denoising and segmentation
then modeling products (e.g., Autodesk ReCap, Leica CloudWorx, and SketchUp), to create BIM model

The whole manual process may cost around 20 h/m2, as well as it requires the participation of professionally trained personnel, which is labor-intensive and prone to error [26,27].
[26] J. Jung, S. Hong, S. Jeong, S. Kim, H. Cho, S. Hong, J. Heo, Productive modeling for development of as-built bim of existing indoor structures, Autom. Constr. 42 (2014) 68–77, [https://doi.org/10.1016/j.autcon.2014.02.021](https://doi.org/10.1016/j.autcon.2014.02.021) .

[27] A.R.A. Usmani, A. Elshafey, M. Gheisari, C. Chai, E.B. Aminudin, C.S. Tan, A scan to as-built building information modeling workflow: a case study in malaysia, J. Eng. Des. Technol. 18 (4) (2020) 923–940, https://doi.org/10.1108/JEDT-07- 2019-0182.

improve efficiency, some semi-automatic/automatic commercial software (i.e., Pointcab, Terrasolid, and ContextCapture)
pointcab: can create sections, plans from point clouds. Measure room areas. Interactive views from point clouds on cloud by moving thru points like google earth. Can georeference multiple scans together . 
https://www.youtube.com/watch?v=Bn-8g0S3-B4

terrasolid: can select multiple segmented elements and group them in same category. Can select elements that are not needed/ artifacts/ elements that block the view and hide them to later remove from scan. [https://www.youtube.com/watch?v=-SJzFXnOr-k](https://www.youtube.com/watch?v=-SJzFXnOr-k) [https://www.youtube.com/watch?v=65bu7nMqKeQ](https://www.youtube.com/watch?v=65bu7nMqKeQ)

contextcapture: 
automatic triangle generation , triangulation, 3d reconstruction , texture mapping and reconstruction costraints
can generate point clouds, auto photos and meshes
can take measurements

on premise or saas
meshing on cloud using parallel processing

is it mostly for urban scale?

Can be imported to cde’s

Scan to BIM : for buildings without digital design information,
“Scan compared to BIM: for updating the existing as-designed model based on scanning information,

3D ShapeNets [2]learns a 3D convolutional deep belief network from a shape database. This network can generate and complete shapes, and also repair broken meshes

Research topic : semantic scene completion   hvac
previous paper is old, there are newer ones

**- Literature Review Notes**

Hot points of discussion

1. automated segmentation parameter settings [50], feature-based automatic point clouds segmentation or classification [51–54], and program-based 3D model automatic reconstruction [55,56],

1. (Non-semantic Segmentation) mainly focuses on spatial segmentation [48,57,58] or part segmentation [26,45–47] for indoor point clouds.

1. (Object classification/ recognition) mainly explores the way to identify MEPs [59–61], major

building components [43,62],

**- Method Used**

**- Dataset**

**- Key Metrics**

**- Limitations**

**- Conclusion Summary**

**- Your Notes**

2. Comparison Table

3. Overall Discussion

Compare the papers:

- Which methods are most common?

- Which datasets are used most?

- Which paper performed best?

- What limitations appear repeatedly?

- What research gap remains?

4. Conclusion

Summarize what you learned from the reviewed papers and how it supports your own research.

5. References:

[26] J. Jung, S. Hong, S. Jeong, S. Kim, H. Cho, S. Hong, J. Heo, Productive modeling for development of as-built bim of existing indoor structures, Autom. Constr. 42 (2014) 68–77, [https://doi.org/10.1016/j.autcon.2014.02.021](https://doi.org/10.1016/j.autcon.2014.02.021) .

[45] C. Thomson, J. Boehm, Automatic geometry generation from point clouds for bim, Remote Sens 7 (9) (2015) 11753–11775. doi:Doi: https://doi.org /10.3390/rs70911753. URL https://www.mdpi.com/2072-4292/7/9/11753.

[46] A. Dimitrov, M. Golparvar-Fard, Segmentation of building point cloud models including detailed architectural/structural features and mep systems, Autom. Constr. 51 (2015) 32–45, https://doi.org/10.1016/j.autcon.2014.12.015. [https://www.sciencedirect.com/science/article/pii/S0926580514002593](https://www.sciencedirect.com/science/article/pii/S0926580514002593) .

[47] S. Hong, J. Jung, S. Kim, H. Cho, J. Lee, J. Heo, Semi-automated approach to indoor mapping for 3d as-built building information modeling, Comput. Environ. Urban. Syst. 51 (2015) 34–46, https://doi.org/10.1016/j. compenvurbsys.2015.01.005. https://www.sciencedirect.com/science/article/ pii/S0198971515000198.

[48] J. Jung, C. Stachniss, S. Ju, J. Heo, Automated 3d volumetric reconstruction of multiple-room building interiors for as-built bim, Adv. Eng. Inform. 38 (2018) 811–825, https://doi.org/10.1016/j.aei.2018.10.007. https://www.sciencedirec t.com/science/article/pii/S1474034618300600.

[50] F. Poux, C. Mattes, Z. Selman, L. Kobbelt, Automatic region-growing system for the segmentation of large point clouds, Autom. Constr. 138 (2022), https://doi. org/10.1016/j.autcon.2022.104250.

[51] R. Romero-Jar´en, J. Arranz, Automatic segmentation and classification of bim elements from point clouds, Autom. Constr. 124 (2021) 103576, https://doi.org/ 10.1016/j.autcon.2021.103576. https://www.sciencedirect.com/science/article/ pii/S0926580521000273.

[52] L. Díaz-Vilarino, ˜ B. Conde, S. Lagüela, H. Lorenzo, Automatic detection and segmentation of columns in as-built buildings from point clouds, Remote Sens 7 (11) (2015) 15651–15667, https://doi.org/10.3390/rs71115651. https://www. mdpi.com/2072-4292/7/11/15651. [https://www.mdpi.com/2072-4292 /7/11/15651](https://www.mdpi.com/2072-4292%20/7/11/15651) .

[53] M. Bassier, B. Van Genechten, M. Vergauwen, Classification of sensor independent point cloud data of building objects using random forests, J. Build. Eng. 21 (2019) 468–477, https://doi.org/10.1016/j.jobe.2018.04.027. https:// [www.sciencedirect.com/science/article/pii/S2352710217305703](http://www.sciencedirect.com/science/article/pii/S2352710217305703) .

[54] Y. Cui, Q. Li, B. Yang, W. Xiao, C. Chen, Z. Dong, Automatic 3-d reconstruction of indoor environment with mobile laser scanning point clouds, IEEE J. Select. Top. Appl. Earth Observ. Remote Sens. 12 (2019) 3117–3130, https://doi.org/ 10.1109/JSTARS.2019.2918937.

[55] H. Tran, K. Khoshelham, A. Kealy, L. Diaz-Vilarino, Shape grammar approach to 3D modeling of indoor environments using point clouds, J. Comput. Civ. Eng. 33 (1) (2019), [https://doi.org/10.1061/(ASCE)CP.1943-5487.0000800](https://doi.org/10.1061/(ASCE)CP.1943-5487.0000800) .

[57] H. Macher, T. Landes, P. Grussenmeyer, Point clouds segmentation as base for asbuilt bim creation, in: Y. Yen, K. Weng, H. Cheng (Eds.), 25TH INTERNATIONAL CIPA SYMPOSIUM 2015, ISPRS Annals of the Photogrammetry Remote Sensing and Spatial Information Sciences, 2015, pp. 191–197, 25th International CIPA Symposium 2015, Taipei, TAIWAN, 2015, https://doi.org/10.5194/isprsannalsII-5-W3-191-2015.

[58] J. Jung, C. Stachniss, C. Kim, Automatic room segmentation of 3d laser data using morphological processing, ISPRS Int. J. Geo Inf. 6 (7) (2017), https://doi.org/ 10.3390/ijgi6070206.

[59] H. Son, C. Kim, Automatic segmentation and 3d modeling of pipelines into constituent parts from laser-scan data of the built environment, Autom. Constr. 68 (2016) 203–211, https://doi.org/10.1016/j.autcon.2016.05.010.

[60] M.-M. Sharif, M. Nahangi, C. Haas, J. West, Automated model-based finding of 3d objects in cluttered construction point cloud models, Comput. Aided Civ. Inf. Eng. 32 (11) (2017) 893–908. arXiv:https://onlinelibrary.wiley.com/doi/pdf /10.1111/mice.12306, doi:https://doi.org/10.1111/mice.12306. URL https ://onlinelibrary.wiley.com/doi/abs/10.1111/mice.12306.

[61] B. Wang, C. Yin, H. Luo, J.C. Cheng, Q. Wang, Fully automated generation of parametric bim for mep scenes based on terrestrial laser scanning data, Autom. Constr. 125 (2021) 103615, https://doi.org/10.1016/j.autcon.2021.103615. https://www.sciencedirect.com/science/article/pii/S0926580521000662.

research methods: [https://www.youtube.com/watch?v=GnniAfyFd-4](https://www.youtube.com/watch?v=GnniAfyFd-4) The PRISMA (Preferred Reporting Items for Systematic reviews and Meta-Analyses) framework is a set of evidence-based , minimum reporting items for systematic reviews and meta-analyses. It provides a 27-item checklist and a 4-phase flowchart to ensure transparent, complete, and accurate reporting of study selection, reducing bias in literature reviews

suggested research method for later 
In this work, the PRISMA framework is applied. Specifically, research articles are collected from the Web of Science (WOS) and then screened according to the guidelines of PRISMA. Then, for the screened literature, both bibliometric analysis and technical analysis are conducted. By the end, a thorough discussion is provided, which answers the questions raised in Section 1.

VOS viewer and Histcite are used as analysis tools in bibliometric analysis,

bibliographic coupling analysis to analyze the main subtopics related to indoor Scan-to-BIM.