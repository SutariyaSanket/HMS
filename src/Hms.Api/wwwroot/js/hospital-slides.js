// Paths are relative to wwwroot. Slides play in ascending order.
// active, ShowOnHomepage, ShowOnAdminLogin, ShowOnPatientLogin and
// ShowOnPatientDashboard default to true.
// Set any of these to false on a slide to exclude it from that placement.
const hospitalBanners = [
    {
        order: 1,
        ShowOnPatientDashboard: true,
        src: 'img/hospital/1.png',
        webpSrc: 'img/hospital/1.webp',
        mobileSrc: 'img/hospital/1-960.webp',
        alt: 'Sanjeevani Multispeciality Hospital. Cardiology, neurology, gastroenterology, general surgery, obstetrics and gynaecology, orthopaedics and urology.'
    },
    {
        order: 2,
        ShowOnPatientDashboard: true,
        src: 'img/hospital/2.png',
        webpSrc: 'img/hospital/2.webp',
        mobileSrc: 'img/hospital/2-960.webp',
        alt: '24-hour emergency care with ambulance service, trauma care and ICU support.'
    },
    {
        order: 3,
        ShowOnPatientDashboard: true,
        src: 'img/hospital/3.png',
        webpSrc: 'img/hospital/3.webp',
        mobileSrc: 'img/hospital/3-960.webp',
        alt: 'Meet our doctors and specialists. Book an appointment for you or your family.',
        href: '/pages/login.html?next=booking'
    },
    {
        order: 4,
        ShowOnPatientDashboard: true,
        src: 'img/hospital/4.png',
        webpSrc: 'img/hospital/4.webp',
        mobileSrc: 'img/hospital/4-960.webp',
        alt: 'Modern operation theatres with a specialist surgical team and real-time monitoring.'
    },
    {
        order: 5,
        ShowOnPatientDashboard: true,
        src: 'img/hospital/5.png',
        webpSrc: 'img/hospital/5.webp',
        mobileSrc: 'img/hospital/5-960.webp',
        alt: 'Diagnostic services include MRI, CT scans, X-rays, ultrasound and pathology.'
    },
    {
        order: 6,
        ShowOnPatientDashboard: true,
        src: 'img/hospital/6.png',
        webpSrc: 'img/hospital/6.webp',
        mobileSrc: 'img/hospital/6-960.webp',
        alt: '24-hour hospital pharmacy for prescriptions, healthcare products and pharmacist guidance.'
    },
    {
        order: 7,
        ShowOnPatientDashboard: true,
        src: 'img/hospital/7.png',
        webpSrc: 'img/hospital/7.webp',
        mobileSrc: 'img/hospital/7-960.webp',
        alt: 'Patient-centred care with personalised treatment, bedside support and recovery facilities.'
    }
];
