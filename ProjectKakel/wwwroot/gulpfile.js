'use strict'
const gulp = require('gulp');

const transpileSassToCss = (cb) => {
    cb();
};

const timedFunc = (cb) => {
    setTimeout(() => {
        transpileSassToCss(cb);
    }, 3000);
};

exports.default = timedFunc;